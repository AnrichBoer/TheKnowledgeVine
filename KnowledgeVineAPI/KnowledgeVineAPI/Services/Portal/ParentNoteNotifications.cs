using System.Globalization;
using System.Net;
using System.Threading.Channels;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Services.Mail;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record ParentNoteShare(Guid StudentId, string ChildFirstName, DateOnly UpdateDate);

public interface IParentNoteShareQueue
{
    void Enqueue(ParentNoteShare share);
}

public static class ParentNoteShareRules
{
    public static bool IsFirstShare(bool previouslyShared, bool shared) => shared && !previouslyShared;
}

public sealed class ParentNoteShareQueue(ILogger<ParentNoteShareQueue> logger) : IParentNoteShareQueue
{
    private readonly Channel<ParentNoteShare> channel = Channel.CreateUnbounded<ParentNoteShare>(
        new UnboundedChannelOptions { SingleReader = true });

    internal ChannelReader<ParentNoteShare> Reader => channel.Reader;

    public void Enqueue(ParentNoteShare share)
    {
        if (!channel.Writer.TryWrite(share))
            logger.LogWarning("Parent note mail was not queued.");
    }
}

public sealed class ParentNoteShareWorker(
    ParentNoteShareQueue queue, IServiceScopeFactory scopes, ILogger<ParentNoteShareWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var share in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ParentNoteNotifications>()
                    .DeliverAsync(previouslyShared: false, shared: true, share, CancellationToken.None);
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
    IConfiguration configuration, IHostEnvironment environment, ILogger<ParentNoteNotifications> logger)
{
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

    private bool Accepts(string email)
    {
        var allowed = configuration.GetSection("Portal:Mail:AllowedRecipients").Get<string[]>() ?? [];
        return allowed.Length == 0 || allowed.Contains(email, StringComparer.OrdinalIgnoreCase);
    }

    internal async Task<IReadOnlyList<string>> ActiveParentEmailsAsync(Guid studentId, CancellationToken ct) =>
        await (
            from link in db.ParentStudents.AsNoTracking()
            join user in db.Users.AsNoTracking() on link.ParentUserId equals user.Id
            join student in db.Students.AsNoTracking() on link.StudentId equals student.Id
            join membership in db.UserRoles.AsNoTracking() on user.Id equals membership.UserId
            join role in db.Roles.AsNoTracking() on membership.RoleId equals role.Id
            where link.StudentId == studentId && student.IsActive && user.IsActive && user.EmailConfirmed
                && user.PasswordHash != null && user.PasswordHash != ""
                && user.Email != null && user.Email != ""
                && role.NormalizedName == "PARENT"
            select user.Email!
        ).Distinct().ToListAsync(ct);

    private static string OneLine(string value) => value.Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal).Trim();
}
