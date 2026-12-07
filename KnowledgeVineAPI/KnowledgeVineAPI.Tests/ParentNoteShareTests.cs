using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Mail;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace KnowledgeVineAPI.Tests;

public class ParentNoteShareTests
{
    private const string Secret = "Willow counted three beetles in the garden.";
    private static readonly DateOnly Day = new(2026, 10, 15);

    [Fact]
    public async Task EmailsLinkedParentsOnceOnFirstShareAndNotOnCorrection()
    {
        await using var db = await School.Create();
        var transport = new FakeTransport();
        var mail = Mail(db, transport);
        var share = new ParentNoteShare(db.Child.Id, "Willow", Day);
        await mail.DeliverAsync(previouslyShared: false, shared: true, share, CancellationToken.None);

        Assert.Equal(2, transport.Messages.Count);
        Assert.Contains(transport.Messages, message => message.Recipient == db.Parent.Email);
        Assert.Contains(transport.Messages, message => message.Recipient == db.SecondParent.Email);
        Assert.DoesNotContain(transport.Messages, message => message.Recipient == db.Inactive.Email
            || message.Recipient == db.Pending.Email || message.Recipient == db.OtherParent.Email
            || message.Recipient == db.Teacher.Email);
        foreach (var message in transport.Messages)
        {
            var link = "https://school.example.test/portal/parent";
            Assert.Equal($"A new note for Willow from 15 October 2026 is ready.\n{link}\n", message.TextBody);
            Assert.Equal("A new note for Willow is ready", message.Subject);
            Assert.Contains(link, message.HtmlBody);
            Assert.DoesNotContain(Secret, message.TextBody);
            Assert.DoesNotContain(Secret, message.HtmlBody);
            Assert.DoesNotContain(Secret, message.Subject);
        }

        await mail.DeliverAsync(previouslyShared: true, shared: true, share, CancellationToken.None);
        await mail.DeliverAsync(previouslyShared: false, shared: false, share, CancellationToken.None);
        Assert.Equal(2, transport.Messages.Count);

        await Mail(db, transport, new() { ["Portal:Mail:NotifyParentsOnShare"] = "false" })
            .DeliverAsync(false, true, share, CancellationToken.None);
        Assert.Equal(2, transport.Messages.Count);

        var allowed = new FakeTransport();
        await Mail(db, allowed, new() { ["Portal:Mail:AllowedRecipients:0"] = db.Parent.Email! }, development: true)
            .DeliverAsync(false, true, share, CancellationToken.None);
        Assert.Equal(db.Parent.Email, Assert.Single(allowed.Messages).Recipient);
    }

    [Fact]
    public async Task ShareSucceedsWhenEmailSendThrows()
    {
        await using var db = await School.Create();
        var share = new ParentNoteShare(db.Child.Id, "Willow", Day);
        var failing = new FakeTransport { Fail = true };
        await Mail(db, failing).DeliverAsync(false, true, share, CancellationToken.None);
        Assert.Empty(failing.Messages);

        var unconfigured = new FakeTransport { IsAvailable = false };
        await Mail(db, unconfigured).DeliverAsync(false, true, share, CancellationToken.None);
        Assert.Empty(unconfigured.Messages);

        await Mail(db, new FakeTransport(), new() { ["Portal:PublicUrl"] = "not a url" })
            .DeliverAsync(false, true, share, CancellationToken.None);
    }

    [Fact]
    public async Task EmailsOnceWhenTheNoteBecomesVisibleAndSkipsAlertParents()
    {
        await using var db = await School.Create();
        var release = new DateTime(2026, 10, 15, 14, 0, 0, DateTimeKind.Utc);
        var clock = new Clock(new DateTimeOffset(release.AddHours(-2), TimeSpan.Zero));
        var transport = new FakeTransport();
        var mail = Mail(db, transport, new()
        {
            ["Portal:Notifications:Mode"] = "Preview",
            ["Portal:Notifications:GenerationEnabled"] = "true",
            ["Portal:Notifications:SendingEnabled"] = "true",
            ["Portal:Notifications:WorkerEnabled"] = "true",
            ["Portal:Notifications:ActivatedAt"] = "2026-01-01T00:00:00Z"
        }, clock: clock);
        db.Context.NotificationPreferences.Add(new()
        {
            UserId = db.SecondParent.Id, EmailFallbackEnabled = true, EnabledAt = release, UpdatedAt = release, Version = 1
        });
        db.Context.ParentNoteShareEnabled.Add(new()
        {
            Id = 1, EnabledAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
        await db.Context.SaveChangesAsync();

        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Empty(transport.Messages);

        var note = await db.Context.DailyUpdates.SingleAsync();
        db.Context.DailyUpdateRevisions.Add(Released(db, note, release, 1));
        await db.Context.SaveChangesAsync();
        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Empty(transport.Messages);

        clock.Now = new DateTimeOffset(release, TimeSpan.Zero);
        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        var message = Assert.Single(transport.Messages);
        Assert.Equal(db.Parent.Email, message.Recipient);
        Assert.DoesNotContain(Secret, message.TextBody);

        db.Context.DailyUpdateRevisions.Add(Released(db, note, release.AddHours(1), 2));
        await db.Context.SaveChangesAsync();
        clock.Now = new DateTimeOffset(release.AddHours(1), TimeSpan.Zero);
        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Single(transport.Messages);
        Assert.Equal(note.Id, Assert.Single(await db.Context.ParentNoteShareMails.ToListAsync()).DailyUpdateId);
    }

    [Fact]
    public async Task SecondRunAndRestartSendNothingForAlreadyNotifiedNotes()
    {
        var root = new Microsoft.EntityFrameworkCore.Storage.InMemoryDatabaseRoot();
        await using var db = await School.Create(root);
        var enabled = new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
        var release = new DateTime(2026, 12, 8, 14, 0, 0, DateTimeKind.Utc);
        var clock = new Clock(new DateTimeOffset(release, TimeSpan.Zero));
        db.Context.ParentNoteShareEnabled.Add(new() { Id = 1, EnabledAt = enabled });
        var note = await db.Context.DailyUpdates.SingleAsync();
        note.UpdateDate = new DateOnly(2026, 12, 8);
        db.Context.DailyUpdateRevisions.Add(Released(db, note, release, 1));
        await db.Context.SaveChangesAsync();

        var transport = new FakeTransport();
        var mail = Mail(db, transport, clock: clock);
        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Equal(2, transport.Messages.Count);

        await mail.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Equal(2, transport.Messages.Count);

        await using var restartedDb = db.OpenFresh();
        var restarted = Mail(restartedDb, transport, clock: clock);
        await restarted.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Equal(2, transport.Messages.Count);
        Assert.Equal(note.Id, Assert.Single(await restartedDb.ParentNoteShareMails.Select(row => row.DailyUpdateId).ToListAsync()));
    }

    [Fact]
    public async Task BackfilledAndPreEnablementNotesSendNothing()
    {
        await using var db = await School.Create();
        var enabled = new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
        var clock = new Clock(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero));
        db.Context.ParentNoteShareEnabled.Add(new() { Id = 1, EnabledAt = enabled });
        var backfilled = await db.Context.DailyUpdates.SingleAsync();
        var backfilledRelease = new DateTime(2026, 10, 15, 14, 0, 0, DateTimeKind.Utc);
        db.Context.DailyUpdateRevisions.Add(Released(db, backfilled, backfilledRelease, 1));
        db.Context.ParentNoteShareMails.Add(new() { DailyUpdateId = backfilled.Id, SentAt = enabled });

        var missedByBackfill = new DailyUpdate
        {
            StudentId = db.Child.Id, UpdateDate = new DateOnly(2026, 10, 16), NoteText = Secret, Status = DailyUpdateStatuses.Shared,
            CreatedByUserId = db.Teacher.Id, UpdatedByUserId = db.Teacher.Id, PublicationEpoch = 1,
            CreatedAt = backfilledRelease, UpdatedAt = backfilledRelease, SharedAt = backfilledRelease, Version = 1
        };
        db.Context.DailyUpdates.Add(missedByBackfill);
        await db.Context.SaveChangesAsync();
        db.Context.DailyUpdateRevisions.Add(Released(db, missedByBackfill, backfilledRelease.AddDays(1), 1));
        await db.Context.SaveChangesAsync();

        var transport = new FakeTransport();
        await Mail(db, transport, clock: clock).ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Empty(transport.Messages);
    }

    [Fact]
    public async Task UnreadableNotificationStateSendsNothing()
    {
        await using var db = await School.Create();
        var release = new DateTime(2026, 12, 8, 14, 0, 0, DateTimeKind.Utc);
        var clock = new Clock(new DateTimeOffset(release, TimeSpan.Zero));
        db.Context.ParentNoteShareEnabled.Add(new()
        {
            Id = 1, EnabledAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
        var note = await db.Context.DailyUpdates.SingleAsync();
        note.UpdateDate = new DateOnly(2026, 12, 8);
        db.Context.DailyUpdateRevisions.Add(Released(db, note, release, 1));
        await db.Context.SaveChangesAsync();

        var transport = new FakeTransport();
        var logger = new RecordingLogger();
        var denied = Mail(db, transport, clock: clock, logger: logger, state: new ThrowingState());
        await denied.ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Empty(transport.Messages);
        Assert.Contains(LogLevel.Error, logger.Levels);

        logger.Levels.Clear();
        db.Context.ParentNoteShareEnabled.RemoveRange(db.Context.ParentNoteShareEnabled);
        await db.Context.SaveChangesAsync();
        await Mail(db, transport, clock: clock, logger: logger).ReleaseNewlyVisibleAsync(CancellationToken.None);
        Assert.Empty(transport.Messages);
        Assert.Contains(LogLevel.Error, logger.Levels);
    }

    [Fact]
    public void BackfillScriptKeepsExistingRowsAndGuardsMissingRoles()
    {
        var sql = PortalSql.ReadResource("parent_note_share_v1.sql");
        Assert.Contains("ON CONFLICT (daily_update_id) DO NOTHING", sql, StringComparison.Ordinal);
        Assert.Contains("ON CONFLICT (id) DO NOTHING", sql, StringComparison.Ordinal);
        Assert.Contains("pg_roles", sql, StringComparison.Ordinal);
        Assert.Contains("ALTER TABLE public.parent_feed_seen OWNER TO knowledgevine_migrator", sql, StringComparison.Ordinal);
        Assert.Contains("ALTER TABLE public.parent_note_share_mail OWNER TO knowledgevine_migrator", sql, StringComparison.Ordinal);
        Assert.Contains("ALTER TABLE public.parent_note_share_enabled OWNER TO knowledgevine_migrator", sql, StringComparison.Ordinal);
        Assert.Contains("GRANT SELECT, INSERT, UPDATE ON TABLE", sql, StringComparison.Ordinal);
        Assert.Contains("GRANT USAGE, SELECT ON SEQUENCE", sql, StringComparison.Ordinal);
        Assert.Contains("knowledgevine_app", sql, StringComparison.Ordinal);
    }

    private static DailyUpdateRevision Released(School db, DailyUpdate note, DateTime release, int version) => new()
    {
        Id = Guid.NewGuid(), DailyUpdateId = note.Id, SourceVersion = version, PublicationEpoch = note.PublicationEpoch,
        ContentJson = "{}", Decision = "approved", SubmittedByUserId = db.Teacher.Id, SubmittedAt = release,
        EarliestReleaseAt = release, ReviewedByUserId = db.Teacher.Id, ReviewedAt = release, ReleaseAt = release, Version = 1
    };

    private static ParentNoteNotifications Mail(School db, FakeTransport transport,
        Dictionary<string, string?>? settings = null, bool development = false, TimeProvider? clock = null,
        ILogger<ParentNoteNotifications>? logger = null, IParentNoteShareState? state = null) =>
        Mail(db.Context, transport, settings, development, clock, logger, state);

    private static ParentNoteNotifications Mail(PortalDbContext db, FakeTransport transport,
        Dictionary<string, string?>? settings = null, bool development = false, TimeProvider? clock = null,
        ILogger<ParentNoteNotifications>? logger = null, IParentNoteShareState? state = null)
    {
        var time = clock ?? TimeProvider.System;
        var values = new Dictionary<string, string?> { ["Portal:PublicUrl"] = "https://school.example.test" };
        if (settings is not null) foreach (var (key, value) in settings) values[key] = value;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var alerts = new Dictionary<string, string?>(values);
        if (!Uri.TryCreate(alerts["Portal:PublicUrl"], UriKind.Absolute, out _)) alerts["Portal:PublicUrl"] = "https://school.example.test";
        var alertConfiguration = new ConfigurationBuilder().AddInMemoryCollection(alerts).Build();
        var environment = new Environment(development ? "Development" : "Production");
        return new(db, transport, new PortalMailTemplates(configuration, environment), configuration, environment,
            new PortalNotificationOptions(alertConfiguration, environment), time,
            logger ?? NullLogger<ParentNoteNotifications>.Instance,
            state ?? new ParentNoteShareState(db, time));
    }

    private sealed class Clock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class School : IAsyncDisposable
    {
        public PortalDbContext Context { get; }
        public PortalUser Teacher { get; }
        public PortalUser Parent { get; }
        public PortalUser SecondParent { get; }
        public PortalUser Inactive { get; }
        public PortalUser Pending { get; }
        public PortalUser OtherParent { get; }
        public Student Child { get; }
        private readonly InMemoryDatabaseRoot root;
        private readonly string databaseName;
        private School(PortalDbContext context, PortalUser teacher, PortalUser parent, PortalUser second, PortalUser inactive,
            PortalUser pending, PortalUser other, Student child, InMemoryDatabaseRoot root, string databaseName)
            => (Context, Teacher, Parent, SecondParent, Inactive, Pending, OtherParent, Child, this.root, this.databaseName)
                = (context, teacher, parent, second, inactive, pending, other, child, root, databaseName);

        public PortalDbContext OpenFresh() => new(Options(databaseName, root));

        public static Task<School> Create(InMemoryDatabaseRoot? root = null)
        {
            root ??= new InMemoryDatabaseRoot();
            return Create(root, Guid.NewGuid().ToString());
        }

        private static async Task<School> Create(InMemoryDatabaseRoot root, string name)
        {
            var db = new PortalDbContext(Options(name, root));
            await db.Database.EnsureCreatedAsync();
            var teacher = Person("Teacher");
            var parent = Person("Parent");
            var second = Person("Second");
            var inactive = Person("Inactive", active: false);
            var pending = Person("Pending", ready: false);
            var other = Person("Other");
            var child = new Student { FirstName = "Willow", LastName = "Fictional" };
            var elsewhere = new Student { FirstName = "Oliver", LastName = "Fictional", IsActive = false };
            var otherChild = new Student { FirstName = "Nora", LastName = "Fictional" };
            db.AddRange(teacher, parent, second, inactive, pending, other, child, elsewhere, otherChild);
            db.UserRoles.AddRange(
                Role(teacher, PortalRoles.TeacherId), Role(parent, PortalRoles.ParentId), Role(second, PortalRoles.ParentId),
                Role(inactive, PortalRoles.ParentId), Role(pending, PortalRoles.ParentId), Role(other, PortalRoles.ParentId));
            db.ParentStudents.AddRange(
                Link(parent, child), Link(second, child), Link(inactive, child), Link(pending, child), Link(teacher, child),
                Link(parent, elsewhere), Link(other, otherChild));
            db.DailyUpdates.Add(new DailyUpdate
            {
                StudentId = child.Id, UpdateDate = Day, NoteText = Secret, Status = DailyUpdateStatuses.Shared,
                CreatedByUserId = teacher.Id, UpdatedByUserId = teacher.Id, SharedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow, Version = 1
            });
            await db.SaveChangesAsync();
            return new(db, teacher, parent, second, inactive, pending, other, child, root, name);
        }

        private static DbContextOptions<PortalDbContext> Options(string name, InMemoryDatabaseRoot root) =>
            new DbContextOptionsBuilder<PortalDbContext>().UseInMemoryDatabase(name, root).Options;

        public ValueTask DisposeAsync() => Context.DisposeAsync();

        private static PortalUser Person(string name, bool active = true, bool ready = true)
        {
            var email = $"{name}-{Guid.NewGuid():N}@example.test";
            return new PortalUser
            {
                FirstName = name, LastName = "Fictional", Email = email, UserName = email,
                NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(),
                EmailConfirmed = ready, IsActive = active, PasswordHash = ready ? "hash" : "",
                SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
            };
        }
        private static IdentityUserRole<Guid> Role(PortalUser user, Guid role) => new() { UserId = user.Id, RoleId = role };
        private static ParentStudent Link(PortalUser parent, Student child) =>
            new() { ParentUserId = parent.Id, StudentId = child.Id, LinkedByUserId = parent.Id };
    }

    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "KnowledgeVineTests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class ThrowingState : IParentNoteShareState
    {
        public Task<IReadOnlyList<PendingParentNote>> ReadPendingAsync(CancellationToken ct) =>
            throw new InvalidOperationException("permission denied for table parent_note_share_mail");
    }

    private sealed class RecordingLogger : ILogger<ParentNoteNotifications>
    {
        public List<LogLevel> Levels { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }

    private sealed class FakeTransport : IEmailTransport
    {
        public bool IsAvailable { get; set; } = true;
        public bool Fail { get; set; }
        public List<EmailContent> Messages { get; } = [];
        public Task SendAsync(EmailContent content, CancellationToken cancellationToken)
        {
            if (Fail) throw new IOException("Fictional delivery failure.");
            Messages.Add(content);
            return Task.CompletedTask;
        }
    }
}
