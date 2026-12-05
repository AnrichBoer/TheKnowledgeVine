using System.Text.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Tests;

public class ParentFeedUnreadTests
{
    private static readonly DateTimeOffset At = new(2026, 10, 15, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions SnapshotJson = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    [Fact]
    public async Task NotesSharedOrCorrectedAfterLastSeenAreNewUntilThatChildFeedIsOpened()
    {
        await using var db = await Family.Create();
        var clock = new Clock(At);
        var feed = new PortalParentService(db.Context, clock);
        var secret = "A corrected discovery stays in the portal.";
        var shared = db.Release(db.Child, new DateOnly(2026, 10, 14), At.UtcDateTime, At.UtcDateTime, "Already shared.");
        var corrected = db.Release(db.Child, new DateOnly(2026, 10, 15), At.UtcDateTime.AddHours(-2), At.UtcDateTime, secret);
        db.Release(db.Child, new DateOnly(2025, 12, 31), At.UtcDateTime, At.UtcDateTime, "Last year.");
        db.Draft(db.Child, new DateOnly(2026, 10, 13), At.UtcDateTime, "Still a draft.");
        db.Release(db.Sibling, new DateOnly(2026, 10, 15), At.UtcDateTime, At.UtcDateTime, "Sibling day.");
        await db.Context.SaveChangesAsync();

        var first = await feed.FeedAsync(db.Parent.Id, db.Child.Id, null, 20, null, CancellationToken.None);
        Assert.Equal(new[] { corrected.Id, shared.Id }, first.Notes.Select(n => n.Id));
        Assert.All(first.Notes, note => Assert.True(note.IsNew));
        Assert.Null(first.SeenBefore);
        Assert.Equal(At.UtcDateTime, await Seen(db, db.Parent.Id, db.Child.Id));

        var again = await feed.FeedAsync(db.Parent.Id, db.Child.Id, null, 20, null, CancellationToken.None);
        Assert.All(again.Notes, note => Assert.False(note.IsNew));
        Assert.Equal(At, again.SeenBefore);

        db.Correct(corrected, At.UtcDateTime.AddHours(1));
        var fresh = db.Release(db.Child, new DateOnly(2026, 10, 16), At.UtcDateTime.AddMinutes(30), At.UtcDateTime.AddMinutes(30), "A later share.");
        await db.Context.SaveChangesAsync();
        clock.Now = At.AddHours(1);
        var after = await feed.FeedAsync(db.Parent.Id, db.Child.Id, null, 20, null, CancellationToken.None);
        Assert.False(after.Notes.Single(n => n.Id == shared.Id).IsNew);
        Assert.True(after.Notes.Single(n => n.Id == corrected.Id).IsNew);
        Assert.True(after.Notes.Single(n => n.Id == fresh.Id).IsNew);
        Assert.Equal(secret, after.Notes.Single(n => n.Id == corrected.Id).NoteText);
        Assert.Equal(At.AddHours(1).UtcDateTime, await Seen(db, db.Parent.Id, db.Child.Id));

        var sibling = await feed.FeedAsync(db.Parent.Id, db.Sibling.Id, null, 20, null, CancellationToken.None);
        Assert.True(Assert.Single(sibling.Notes).IsNew);
        var other = await feed.FeedAsync(db.OtherParent.Id, db.Child.Id, null, 20, null, CancellationToken.None);
        Assert.Contains(other.Notes, note => note.Id == shared.Id && note.IsNew);
        Assert.Equal(At.AddHours(1).UtcDateTime, await Seen(db, db.Parent.Id, db.Child.Id));
        Assert.Equal(clock.Now.UtcDateTime, await Seen(db, db.OtherParent.Id, db.Child.Id));

        clock.Now = At.AddHours(2);
        var direct = await feed.NoteAsync(db.Parent.Id, db.Child.Id, shared.Id, CancellationToken.None);
        Assert.False(direct.IsNew);
        Assert.Equal(At.AddHours(1).UtcDateTime, await Seen(db, db.Parent.Id, db.Child.Id));
    }

    [Fact]
    public async Task EarlierPagesUseTheThresholdFromWhenTheFeedWasOpened()
    {
        await using var db = await Family.Create();
        var clock = new Clock(At);
        var feed = new PortalParentService(db.Context, clock);
        foreach (var day in new[] { 1, 2, 3 })
            db.Release(db.Child, new DateOnly(2026, 1, day), At.UtcDateTime, At.UtcDateTime, "Day " + day);
        await db.Context.SaveChangesAsync();

        var first = await feed.FeedAsync(db.Parent.Id, db.Child.Id, null, 2, null, CancellationToken.None);
        Assert.Equal(2, first.Notes.Length);
        Assert.All(first.Notes, note => Assert.True(note.IsNew));
        Assert.Null(first.SeenBefore);
        clock.Now = At.AddMinutes(5);
        var earlier = await feed.FeedAsync(db.Parent.Id, db.Child.Id, first.NextBefore, 2, "", CancellationToken.None);
        Assert.True(Assert.Single(earlier.Notes).IsNew);
        Assert.Equal(At.UtcDateTime, await Seen(db, db.Parent.Id, db.Child.Id));
    }

    private static async Task<DateTime> Seen(Family db, Guid parent, Guid child) =>
        DateTime.SpecifyKind((await db.Context.ParentFeedSeen.AsNoTracking()
            .SingleAsync(x => x.ParentUserId == parent && x.StudentId == child)).LastSeenAt, DateTimeKind.Utc);

    private sealed class Clock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Family : IAsyncDisposable
    {
        public PortalDbContext Context { get; }
        public PortalUser Teacher { get; }
        public PortalUser Parent { get; }
        public PortalUser OtherParent { get; }
        public Student Child { get; }
        public Student Sibling { get; }
        private Family(PortalDbContext context, PortalUser teacher, PortalUser parent, PortalUser other, Student child, Student sibling)
            => (Context, Teacher, Parent, OtherParent, Child, Sibling) = (context, teacher, parent, other, child, sibling);

        public static async Task<Family> Create()
        {
            var db = new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            await db.Database.EnsureCreatedAsync();
            var teacher = Person("Teacher");
            var parent = Person("Parent");
            var other = Person("Other");
            var child = new Student { FirstName = "Willow", LastName = "Fictional" };
            var sibling = new Student { FirstName = "Oliver", LastName = "Fictional" };
            db.AddRange(teacher, parent, other, child, sibling);
            db.UserRoles.AddRange(new IdentityUserRole<Guid> { UserId = parent.Id, RoleId = PortalRoles.ParentId },
                new IdentityUserRole<Guid> { UserId = other.Id, RoleId = PortalRoles.ParentId });
            db.ParentStudents.AddRange(Link(parent, child), Link(parent, sibling), Link(other, child));
            await db.SaveChangesAsync();
            return new(db, teacher, parent, other, child, sibling);
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();

        public DailyUpdate Release(Student child, DateOnly date, DateTime sharedAt, DateTime updatedAt, string text)
        {
            var note = new DailyUpdate
            {
                StudentId = child.Id, UpdateDate = date, NoteText = text, Status = DailyUpdateStatuses.Shared,
                CreatedByUserId = Teacher.Id, UpdatedByUserId = Teacher.Id, SharedAt = sharedAt, ReleaseAt = sharedAt,
                CreatedAt = updatedAt, UpdatedAt = updatedAt, Version = 1, PublicationEpoch = 1
            };
            Context.DailyUpdates.Add(note);
            Context.DailyUpdateRevisions.Add(Revision(note, sharedAt));
            return note;
        }

        public void Draft(Student child, DateOnly date, DateTime updatedAt, string text) =>
            Context.DailyUpdates.Add(new DailyUpdate
            {
                StudentId = child.Id, UpdateDate = date, NoteText = text, Status = DailyUpdateStatuses.Draft,
                CreatedByUserId = Teacher.Id, UpdatedByUserId = Teacher.Id, CreatedAt = updatedAt, UpdatedAt = updatedAt, Version = 1
            });

        public void Correct(DailyUpdate note, DateTime updatedAt)
        {
            note.UpdatedAt = updatedAt;
            var revision = Context.DailyUpdateRevisions.Local.Single(r => r.DailyUpdateId == note.Id);
            var snapshot = JsonSerializer.Deserialize<DailyUpdate>(revision.ContentJson, SnapshotJson)!;
            snapshot.UpdatedAt = updatedAt;
            revision.ContentJson = JsonSerializer.Serialize(snapshot, SnapshotJson);
        }

        private DailyUpdateRevision Revision(DailyUpdate note, DateTime sharedAt) => new()
        {
            Id = Guid.NewGuid(), DailyUpdateId = note.Id, SourceVersion = 1, PublicationEpoch = 1,
            ContentJson = JsonSerializer.Serialize(note, SnapshotJson), SubmittedByUserId = Teacher.Id,
            SubmittedAt = sharedAt, EarliestReleaseAt = sharedAt, Decision = "approved", ReviewedByUserId = Teacher.Id,
            ReviewedAt = sharedAt, ReleaseAt = sharedAt, Feedback = "", Version = 1
        };

        private static PortalUser Person(string name)
        {
            var email = $"{name}-{Guid.NewGuid():N}@example.test";
            return new PortalUser
            {
                FirstName = name, LastName = "Fictional", Email = email, UserName = email,
                NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(),
                EmailConfirmed = true, IsActive = true, PasswordHash = "hash",
                SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
            };
        }
        private static ParentStudent Link(PortalUser parent, Student child) =>
            new() { ParentUserId = parent.Id, StudentId = child.Id, LinkedByUserId = parent.Id };
    }
}
