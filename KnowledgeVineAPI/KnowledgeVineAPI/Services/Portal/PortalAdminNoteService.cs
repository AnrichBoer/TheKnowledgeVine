using KnowledgeVineAPI.Data;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record AdminNoteTeacher(Guid Id, string Name);
public sealed record AdminDailyNote(Guid StudentId, string FirstName, string LastName,
    AdminNoteTeacher[] Teachers, string Status, DateTime? SubmittedAt, DateTime? ReleaseAt,
    DateTime? UpdatedAt, string? UpdatedByName, Guid? NoteId = null, bool IsReleased = false,bool HasWorkingCopy=false);
public sealed record AdminNoteOverview(DateOnly Today, DateOnly Date, DateTimeOffset ServerTime,
    DateTimeOffset NextReleaseAt, int Total, int Submitted, int Outstanding, int Released, AdminDailyNote[] Students, int AwaitingReview=0, int ChangesRequested=0, int Approved=0);

public sealed class PortalAdminNoteService(PortalDbContext db, TimeProvider clock)
{
    public async Task<AdminNoteOverview> OverviewAsync(DateOnly? date, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = PortalSchoolTime.Date(now);
        var selected = date ?? today;
        if (selected > today) throw new PortalAdminException(400, "Choose today or an earlier school date.");
        var rows = await (from s in db.Students.AsNoTracking()
                          where s.IsActive
                          join n in db.DailyUpdates.Where(n => n.UpdateDate == selected) on s.Id equals n.StudentId into groupedNotes
                          from n in groupedNotes.DefaultIfEmpty()
                          orderby s.LastName, s.FirstName, s.Id
                          select new { s.Id, s.FirstName, s.LastName, Status = n == null ? "not_started" : n.Status,
                              SubmittedAt = n == null ? null : n.SharedAt, ReleaseAt = n == null ? null : n.ReleaseAt,
                              UpdatedAt = n == null ? null : (DateTime?)n.UpdatedAt,
                              UpdatedBy = n == null ? null : (Guid?)n.UpdatedByUserId }).ToArrayAsync(ct);
        var people = await (from link in db.StudentTeachers.AsNoTracking() join teacher in db.Users on link.TeacherUserId equals teacher.Id
                            select new { link.StudentId, teacher.Id, Name = teacher.FirstName + " " + teacher.LastName }).ToArrayAsync(ct);
        var editorIds = rows.Where(n => n.UpdatedBy != null).Select(n => n.UpdatedBy!.Value).Distinct().ToArray();
        var editors = await db.Users.AsNoTracking().Where(u => editorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, ct);
        var studentIds=rows.Select(r=>r.Id).ToArray();
        var notes=await db.DailyUpdates.AsNoTracking().Where(n=>studentIds.Contains(n.StudentId) && n.UpdateDate==selected).ToArrayAsync(ct);
        var summaries=await PortalNoteReviewService.Summaries(db,notes,now.UtcDateTime,ct);
        var working=await db.WorkingCopies.AsNoTracking().Where(w=>w.UpdateDate==selected&&w.State=="active"&&studentIds.Contains(w.StudentId)).Select(w=>w.StudentId).ToArrayAsync(ct);
        var students = rows.Select(row => new AdminDailyNote(row.Id, row.FirstName, row.LastName,
            people.Where(p => p.StudentId == row.Id).OrderBy(p => p.Name).ThenBy(p => p.Id)
                .Select(p => new AdminNoteTeacher(p.Id, p.Name)).ToArray(),
            notes.FirstOrDefault(n=>n.StudentId==row.Id) is { } note ? summaries[note.Id].Status : working.Contains(row.Id)?"draft":"not_started",
            row.SubmittedAt, notes.FirstOrDefault(n=>n.StudentId==row.Id) is { } scheduled ? summaries[scheduled.Id].ReleaseAt : null, row.UpdatedAt,
            row.UpdatedBy.HasValue ? editors.GetValueOrDefault(row.UpdatedBy.Value) : null,
            notes.FirstOrDefault(n=>n.StudentId==row.Id)?.Id,
            notes.FirstOrDefault(n=>n.StudentId==row.Id) is { } published && summaries[published.Id].IsReleased,working.Contains(row.Id))).ToArray();
        var submitted = students.Count(s => s.Status is "awaiting_review" or "approved" or "released");
        return new(today, selected, now, PortalSchoolTime.NextRelease(now), students.Length, submitted,
            students.Length - submitted, students.Count(s => s.IsReleased), students, students.Count(s=>s.Status=="awaiting_review"), students.Count(s=>s.Status=="changes_requested"), students.Count(s=>s.Status=="approved"));
    }
}
