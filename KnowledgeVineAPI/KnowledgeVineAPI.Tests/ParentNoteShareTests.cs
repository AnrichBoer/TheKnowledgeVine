using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Mail;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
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

    private static ParentNoteNotifications Mail(School db, FakeTransport transport,
        Dictionary<string, string?>? settings = null, bool development = false)
    {
        var values = new Dictionary<string, string?> { ["Portal:PublicUrl"] = "https://school.example.test" };
        if (settings is not null) foreach (var (key, value) in settings) values[key] = value;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var environment = new Environment(development ? "Development" : "Production");
        return new(db.Context, transport, new PortalMailTemplates(configuration, environment), configuration, environment,
            NullLogger<ParentNoteNotifications>.Instance);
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
        private School(PortalDbContext context, PortalUser teacher, PortalUser parent, PortalUser second, PortalUser inactive,
            PortalUser pending, PortalUser other, Student child)
            => (Context, Teacher, Parent, SecondParent, Inactive, Pending, OtherParent, Child)
                = (context, teacher, parent, second, inactive, pending, other, child);

        public static async Task<School> Create()
        {
            var db = new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            await db.Database.EnsureCreatedAsync();
            var teacher = Person("Teacher");
            var parent = Person("Parent");
            var second = Person("Second");
            var inactive = Person("Inactive", active: false);
            var pending = Person("Pending", ready: false);
            var other = Person("Other");
            var child = new Student { FirstName = "Willow", LastName = "Fictional", TeacherUserId = teacher.Id };
            var elsewhere = new Student { FirstName = "Oliver", LastName = "Fictional", TeacherUserId = teacher.Id, IsActive = false };
            var otherChild = new Student { FirstName = "Nora", LastName = "Fictional", TeacherUserId = teacher.Id };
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
            return new(db, teacher, parent, second, inactive, pending, other, child);
        }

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
