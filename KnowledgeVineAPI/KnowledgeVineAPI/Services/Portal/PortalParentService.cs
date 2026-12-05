using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record ParentChild(Guid Id, string FirstName, string LastName);
public sealed record ParentChildren(int Year, DateTimeOffset ServerTime, DateTimeOffset NextYearAt, ParentChild[] Children,
    DateTimeOffset NextReleaseAt);
public sealed record ParentNote(Guid Id, DateOnly UpdateDate, string NoteText, string AuthorName,
    string EditorName, DateTime SharedAt, DateTime UpdatedAt, bool IsEdited, DailyCareDetails? Care = null, bool IsNew = false);
public sealed record ParentFeed(int Year, DateTimeOffset ServerTime, DateTimeOffset NextYearAt,
    ParentChild Child, ParentNote[] Notes, DateOnly? NextBefore, DateTimeOffset NextReleaseAt, DateTimeOffset? SeenBefore = null);
public sealed class PortalParentException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed class PortalParentService(PortalDbContext db, TimeProvider clock)
{
    private static readonly TimeZoneInfo SchoolZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Johannesburg");
    private (int Year, DateTimeOffset Now, DateTimeOffset NextYear) Window()
    {
        var now = clock.GetUtcNow();
        var year = TimeZoneInfo.ConvertTime(now, SchoolZone).Year;
        var next = new DateTime(year + 1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return (year, now, new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(next, SchoolZone)));
    }

    // Keep readiness, enrollment and the family link inside every data query. A cookie
    // or a previously loaded child selector never grants access to a later read.
    private IQueryable<Student> Children(Guid parent) =>
        from s in db.Students.AsNoTracking()
        join link in db.ParentStudents on s.Id equals link.StudentId
        join user in db.Users on link.ParentUserId equals user.Id
        where link.ParentUserId == parent && s.IsActive && user.IsActive && user.EmailConfirmed
            && user.PasswordHash != null && user.PasswordHash != ""
            && (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                where ur.UserId == parent && r.NormalizedName == "PARENT" select ur).Any()
        select s;

    public async Task<ParentChildren> ChildrenAsync(Guid parent, CancellationToken ct)
    {
        var window = Window();
        var children = await Children(parent).OrderBy(s => s.FirstName).ThenBy(s => s.LastName).ThenBy(s => s.Id)
            .Select(s => new ParentChild(s.Id, s.FirstName, s.LastName)).ToArrayAsync(ct);
        return new(window.Year, window.Now, window.NextYear, children, PortalSchoolTime.NextRelease(window.Now));
    }

    private IQueryable<DailyUpdateRevision> Notes(Guid parent, Guid child, int year, DateTime now) =>
        db.DailyUpdateRevisions.AsNoTracking().Where(r=> (r.Decision=="approved" || r.Decision=="legacy") && r.ReleaseAt<=now
            && db.DailyUpdates.Any(n=>n.Id==r.DailyUpdateId && n.StudentId==child && n.PublicationEpoch==r.PublicationEpoch
                && Children(parent).Any(s=>s.Id==n.StudentId) && n.UpdateDate>=new DateOnly(year,1,1) && n.UpdateDate<new DateOnly(year+1,1,1))
            && !db.DailyUpdateRevisions.Any(newer=>newer.DailyUpdateId==r.DailyUpdateId && newer.PublicationEpoch==r.PublicationEpoch
                && newer.SourceVersion>r.SourceVersion && (newer.Decision=="approved" || newer.Decision=="legacy") && newer.ReleaseAt<=now));

    private sealed record ReleasedNote(DailyUpdateRevision Revision, DateOnly Date, string Author, string Editor, bool IsEdited, DateTime FirstReleasedAt);
    private IQueryable<ReleasedNote> ReadNotes(IQueryable<DailyUpdateRevision> notes, int limit=int.MaxValue) =>
        (
        from revision in notes join note in db.DailyUpdates on revision.DailyUpdateId equals note.Id
        join author in db.Users on note.CreatedByUserId equals author.Id
        join editor in db.Users on revision.SubmittedByUserId equals editor.Id
        orderby note.UpdateDate descending
        select new ReleasedNote(revision,note.UpdateDate,author.FirstName+" "+author.LastName,editor.FirstName+" "+editor.LastName,
            db.DailyUpdateRevisions.Any(old=>old.DailyUpdateId==note.Id && old.SourceVersion<revision.SourceVersion && old.PublicationEpoch==revision.PublicationEpoch
                && (old.Decision=="approved" || old.Decision=="legacy")),
            db.DailyUpdateRevisions.Where(old=>old.DailyUpdateId==note.Id && old.PublicationEpoch==revision.PublicationEpoch
                && (old.Decision=="approved" || old.Decision=="legacy") && old.ReleaseAt<=revision.ReleaseAt).Min(old=>old.ReleaseAt)!.Value)).Take(limit);
    private static ParentNote ParentView(ReleasedNote item) {
        var snapshot=item.Revision.Snapshot();
        return new(item.Revision.DailyUpdateId,item.Date,snapshot.NoteText,item.Author,item.Editor,item.FirstReleasedAt,
            snapshot.UpdatedAt,item.IsEdited || (item.Revision.Decision=="legacy" && snapshot.UpdatedAt>item.Revision.ReleaseAt),DailyCareDetails.From(snapshot));
    }

    internal async Task<bool> HasNotificationContent(Guid parent,DateTime from,DateTime to,CancellationToken ct)
    {
        var window=Window();
        var children=await Children(parent).Select(s=>s.Id).ToArrayAsync(ct);
        foreach(var child in children)
            if(await Notes(parent,child,window.Year,window.Now.UtcDateTime).AnyAsync(r=>r.ReleaseAt>=from&&r.ReleaseAt<to,ct))return true;
        return false;
    }

    public async Task<ParentFeed> FeedAsync(Guid parent, Guid childId, DateOnly? before, int limit, string? seenBefore, CancellationToken ct)
    {
        var window = Window();
        if (limit is < 1 or > 50 || (before.HasValue && (before.Value < new DateOnly(window.Year, 1, 1)
            || before.Value > new DateOnly(window.Year + 1, 1, 1))))
            throw new PortalParentException(400, "Choose a valid page of this year's updates.");
        var child = await Children(parent).Where(s => s.Id == childId)
            .Select(s => new ParentChild(s.Id, s.FirstName, s.LastName)).SingleOrDefaultAsync(ct) ?? throw Unavailable();
        var stored = await LastSeenAsync(parent, childId, ct);
        var threshold = stored;
        if (before.HasValue && seenBefore is not null)
            threshold = seenBefore.Length == 0 ? null : ParseSeen(seenBefore);
        var query = Notes(parent, childId, window.Year, window.Now.UtcDateTime);
        if (before.HasValue) query = query.Where(r=>db.DailyUpdates.Any(n=>n.Id==r.DailyUpdateId && n.UpdateDate<before.Value));
        // There is one note per child/date, so the school date is a stable page cursor.
        var raw=await ReadNotes(query,limit+1).ToArrayAsync(ct);
        var page=raw.Select(item => WithNew(ParentView(item), threshold)).ToArray();
        if (!before.HasValue) await MarkSeenAsync(parent, childId, window.Now.UtcDateTime, ct);
        return new(window.Year, window.Now, window.NextYear, child, page.Take(limit).ToArray(),
            page.Length > limit ? page[limit - 1].UpdateDate : null, PortalSchoolTime.NextRelease(window.Now), ToOffset(threshold));
    }

    public async Task<ParentNote> NoteAsync(Guid parent, Guid child, Guid note, CancellationToken ct)
    {
        var window = Window();
        var found=await ReadNotes(Notes(parent,child,window.Year,window.Now.UtcDateTime).Where(r=>r.DailyUpdateId==note)).SingleOrDefaultAsync(ct) ?? throw Unavailable();
        return WithNew(ParentView(found), await LastSeenAsync(parent, child, ct));
    }

    private async Task<DateTime?> LastSeenAsync(Guid parent, Guid child, CancellationToken ct) =>
        await db.ParentFeedSeen.AsNoTracking().Where(x => x.ParentUserId == parent && x.StudentId == child)
            .Select(x => (DateTime?)x.LastSeenAt).SingleOrDefaultAsync(ct);

    private async Task MarkSeenAsync(Guid parent, Guid child, DateTime seenAt, CancellationToken ct)
    {
        var row = await db.ParentFeedSeen.SingleOrDefaultAsync(x => x.ParentUserId == parent && x.StudentId == child, ct);
        if (row is null) db.ParentFeedSeen.Add(new() { ParentUserId = parent, StudentId = child, LastSeenAt = DateTime.SpecifyKind(seenAt, DateTimeKind.Utc) });
        else row.LastSeenAt = DateTime.SpecifyKind(seenAt, DateTimeKind.Utc);
        await db.SaveChangesAsync(ct);
    }

    private static ParentNote WithNew(ParentNote note, DateTime? seen) =>
        note with { IsNew = seen == null || note.SharedAt > seen || note.UpdatedAt > seen };

    private static DateTime ParseSeen(string value)
    {
        if (!DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out var parsed))
            throw new PortalParentException(400, "Choose a valid page of this year's updates.");
        return parsed.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(parsed, DateTimeKind.Utc) : parsed.ToUniversalTime();
    }

    private static DateTimeOffset? ToOffset(DateTime? value) => value is null ? null
        : new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Utc));

    private static PortalParentException Unavailable() => new(404, "This update or child is no longer available to your account. Refresh your children's list or contact the school.");
}
