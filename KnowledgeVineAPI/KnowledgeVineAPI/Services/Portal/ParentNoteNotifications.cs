using System.Globalization;
using System.Net;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Mail;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record ParentNoteShare(Guid StudentId, string ChildFirstName, DateOnly UpdateDate);

public sealed record PendingParentNote(Guid Id, Guid StudentId, string ChildFirstName, DateOnly UpdateDate);

public interface IParentNoteShareState
{
    Task<IReadOnlyList<PendingParentNote>> ReadPendingAsync(CancellationToken ct);
}

public static class ParentNoteShareRules
{
    public static bool IsFirstShare(bool previouslyShared, bool shared) => shared && !previouslyShared;

    public static bool CoveredByUpdateAlert(PortalNotificationOptions options, DateTime now) =>
        options.Enabled && (options.Preview || options.Send) && options.Generate && options.Worker
        && options.ActivatedAt is DateTime activated && activated <= now;
}

public sealed class ParentNoteShareState(PortalDbContext db, TimeProvider clock) : IParentNoteShareState
{
    public async Task<IReadOnlyList<PendingParentNote>> ReadPendingAsync(CancellationToken ct)
    {
        var enabledAt = await db.ParentNoteShareEnabled.AsNoTracking()
            .Where(row => row.Id == 1)
            .Select(row => (DateTime?)row.EnabledAt)
            .SingleOrDefaultAsync(ct);
        if (enabledAt is null)
            throw new InvalidOperationException("Parent note mail has no enabled-at watermark.");

        var now = clock.GetUtcNow();
        var year = TimeZoneInfo.ConvertTime(now, PortalSchoolTime.Zone).Year;
        var start = new DateOnly(year, 1, 1);
        var end = new DateOnly(year + 1, 1, 1);
        var instant = now.UtcDateTime;
        var enabled = DateTime.SpecifyKind(enabledAt.Value, DateTimeKind.Utc);
        return await (
            from note in db.DailyUpdates.AsNoTracking()
            join student in db.Students.AsNoTracking() on note.StudentId equals student.Id
            where student.IsActive && note.UpdateDate >= start && note.UpdateDate < end
                && !db.ParentNoteShareMails.Any(m => m.DailyUpdateId == note.Id)
                && db.DailyUpdateRevisions.Any(r => r.DailyUpdateId == note.Id && r.PublicationEpoch == note.PublicationEpoch
                    && (r.Decision == "approved" || r.Decision == "legacy") && r.ReleaseAt != null
                    && r.ReleaseAt <= instant && r.ReleaseAt > enabled)
            select new PendingParentNote(note.Id, student.Id, student.FirstName, note.UpdateDate)
        ).ToListAsync(ct);
    }
}

public sealed class ParentNoteShareWorker(IServiceScopeFactory scopes, ILogger<ParentNoteShareWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ParentNoteNotifications>()
                    .ReleaseNewlyVisibleAsync(CancellationToken.None);
            }
            catch (Exception error)
            {
                logger.LogWarning("Parent note mail failed ({ErrorType})", error.GetType().Name);
            }
        }
    }
}

public sealed class ParentNoteNotifications(
    PortalDbContext db, IEmailTransport transport, PortalMailTemplates templates,
    IConfiguration configuration, IHostEnvironment environment, PortalNotificationOptions alerts,
    TimeProvider clock, ILogger<ParentNoteNotifications> logger, IParentNoteShareState state)
{
    public async Task ReleaseNewlyVisibleAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("Portal:Mail:NotifyParentsOnShare", true)) return;
        if (!transport.IsAvailable)
        {
            logger.LogWarning("Parent note mail skipped because SMTP is not configured.");
            return;
        }
        if (environment.IsDevelopment()
            && (configuration.GetSection("Portal:Mail:AllowedRecipients").Get<string[]>() ?? []).Length == 0)
        {
            logger.LogWarning("Parent note mail skipped because development SMTP has no allowed recipients.");
            return;
        }

        IReadOnlyList<PendingParentNote> pending;
        try
        {
            pending = await state.ReadPendingAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception error)
        {
            logger.LogError("Parent note mail skipped because notification state could not be read ({ErrorType})", error.GetType().Name);
            return;
        }

        foreach (var note in pending)
        {
            if (!await ClaimAsync(note.Id, ct)) continue;
            await DeliverAsync(previouslyShared: false, shared: true,
                new ParentNoteShare(note.StudentId, note.ChildFirstName, note.UpdateDate), ct);
        }
    }

    public async Task DeliverAsync(bool previouslyShared, bool shared, ParentNoteShare share, CancellationToken ct)
    {
        if (!ParentNoteShareRules.IsFirstShare(previouslyShared, shared)) return;
        if (!configuration.GetValue("Portal:Mail:NotifyParentsOnShare", true)) return;
        try
        {
            if (!transport.IsAvailable)
            {
                logger.LogWarning("Parent note mail skipped because SMTP is not configured.");
                return;
            }
            if (environment.IsDevelopment()
                && (configuration.GetSection("Portal:Mail:AllowedRecipients").Get<string[]>() ?? []).Length == 0)
            {
                logger.LogWarning("Parent note mail skipped because development SMTP has no allowed recipients.");
                return;
            }
            var emails = await ActiveParentEmailsAsync(share.StudentId, ct);
            if (emails.Count == 0) return;
            var origin = templates.PublicOrigin();
            var link = new Uri(origin, "/portal/parent").AbsoluteUri;
            var name = OneLine(share.ChildFirstName);
            var date = share.UpdateDate.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
            var sentence = $"A new note for {name} from {date} is ready.";
            var text = sentence + "\n" + link + "\n";
            var html = $"<p>{WebUtility.HtmlEncode(sentence)}</p><p><a href=\"{WebUtility.HtmlEncode(link)}\">Open the parent portal</a></p>";
            var subject = $"A new note for {name} is ready";
            foreach (var email in emails)
            {
                if (!Accepts(email)) continue;
                try
                {
                    await transport.SendAsync(new EmailContent(email, subject, text, html), ct);
                }
                catch (Exception error)
                {
                    logger.LogWarning("Parent note mail failed ({ErrorType})", error.GetType().Name);
                }
            }
        }
        catch (Exception error)
        {
            logger.LogWarning("Parent note mail failed ({ErrorType})", error.GetType().Name);
        }
    }

    private async Task<bool> ClaimAsync(Guid noteId, CancellationToken ct)
    {
        db.ParentNoteShareMails.Add(new() { DailyUpdateId = noteId, SentAt = clock.GetUtcNow().UtcDateTime });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException error)
        {
            db.ChangeTracker.Clear();
            if (error.InnerException is not PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                logger.LogError("Parent note mail skipped because the sent record could not be saved ({ErrorType})", error.GetType().Name);
            return false;
        }
    }

    private bool Accepts(string email)
    {
        var allowed = configuration.GetSection("Portal:Mail:AllowedRecipients").Get<string[]>() ?? [];
        return allowed.Length == 0 || allowed.Contains(email, StringComparer.OrdinalIgnoreCase);
    }

    internal async Task<IReadOnlyList<string>> ActiveParentEmailsAsync(Guid studentId, CancellationToken ct)
    {
        var covered = ParentNoteShareRules.CoveredByUpdateAlert(alerts, clock.GetUtcNow().UtcDateTime);
        return await (
            from link in db.ParentStudents.AsNoTracking()
            join user in db.Users.AsNoTracking() on link.ParentUserId equals user.Id
            join student in db.Students.AsNoTracking() on link.StudentId equals student.Id
            join membership in db.UserRoles.AsNoTracking() on user.Id equals membership.UserId
            join role in db.Roles.AsNoTracking() on membership.RoleId equals role.Id
            where link.StudentId == studentId && student.IsActive && user.IsActive && user.EmailConfirmed
                && user.PasswordHash != null && user.PasswordHash != ""
                && user.Email != null && user.Email != ""
                && role.NormalizedName == "PARENT"
                && !(covered && db.NotificationPreferences.Any(p => p.UserId == user.Id && p.EmailFallbackEnabled))
            select user.Email!
        ).Distinct().ToListAsync(ct);
    }

    private static string OneLine(string value) => value.Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal).Trim();
}
