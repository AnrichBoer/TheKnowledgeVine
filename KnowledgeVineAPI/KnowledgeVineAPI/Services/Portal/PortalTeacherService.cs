using System.ComponentModel.DataAnnotations;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record TeacherStudent(Guid Id, string FirstName, string LastName, string Status, int? Version,
    DateTime? ReleaseAt = null, bool IsReleased = false, string? ReviewStatus = null, bool HasWorkingCopy = false);
public sealed record TeacherWorklist(DateOnly Today, DateOnly Date, TeacherStudent[] Students);
public sealed record TeacherNote(Guid Id, string NoteText, string Status, int Version, string AuthorName,
    string EditorName, DateTime CreatedAt, DateTime UpdatedAt, DateTime? SharedAt,
    DateTime? ReleaseAt = null, bool IsReleased = false, DailyCareDetails? Care = null, string? ReviewStatus = null, string? ReviewFeedback = null, DateTime? ReviewedAt = null, string? ReviewedByName = null);
public sealed record TeacherEditor(DateOnly Today, DateOnly Date, TeacherStudent Student, TeacherNote? Note,
    WorkingCopyView? WorkingCopy = null, int DraftVersion = 0);
public sealed record SaveTeacherNoteRequest([Required] DateOnly? UpdateDate,
    [Required(AllowEmptyStrings = true), StringLength(2000)] string NoteText,
    [Required] bool? Share, [Range(1, int.MaxValue)] int? ExpectedVersion, DailyCareDetails? Care = null);
public sealed class PortalTeacherException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed class PortalTeacherService(PortalDbContext db, TimeProvider clock, IParentNoteShareQueue shares, ILogger<PortalTeacherService> logger)
{
    private static readonly TimeZoneInfo SchoolZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Johannesburg");
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), SchoolZone).DateTime);

    private DateOnly SchoolDate(DateOnly? date)
    {
        var selected = date ?? Today;
        if (selected > Today) throw new PortalTeacherException(400, "Choose today or an earlier school date.");
        return selected;
    }

    public async Task<TeacherWorklist> WorklistAsync(Guid teacher, DateOnly? date, CancellationToken ct)
    {
        var selected = SchoolDate(date);
        var now = clock.GetUtcNow().UtcDateTime;
        var students = await (from s in db.Students.AsNoTracking()
            where s.IsActive && db.StudentTeachers.Any(t => t.StudentId == s.Id && t.TeacherUserId == teacher)
            join n in db.DailyUpdates.Where(n => n.UpdateDate == selected) on s.Id equals n.StudentId into groupedNotes
            from n in groupedNotes.DefaultIfEmpty()
            orderby s.LastName, s.FirstName, s.Id
            select new TeacherStudent(s.Id, s.FirstName, s.LastName, n == null ? "not_started" : n.Status,
                n == null ? null : (int?)n.Version, n == null ? null : n.ReleaseAt,
                n != null && n.Status == "shared" && n.ReleaseAt != null && n.ReleaseAt <= now)).ToArrayAsync(ct);
        var ids=students.Select(s=>s.Id).ToArray();
        var notes=await db.DailyUpdates.AsNoTracking().Where(n=>ids.Contains(n.StudentId) && n.UpdateDate==selected).ToArrayAsync(ct);
        var summaries=await PortalNoteReviewService.Summaries(db,notes,now,ct);
        var copies=await db.WorkingCopies.AsNoTracking().Where(w=>ids.Contains(w.StudentId)&&w.UpdateDate==selected&&w.State=="active").Select(w=>w.StudentId).ToArrayAsync(ct);
        students=students.Select(s=> { var n=notes.SingleOrDefault(n=>n.StudentId==s.Id); return n==null ? s : s with {
            IsReleased=summaries[n.Id].IsReleased, ReleaseAt=summaries[n.Id].ReleaseAt ?? n.ReleaseAt, ReviewStatus=summaries[n.Id].Status }; }).ToArray();
        students=students.Select(s=>s with {HasWorkingCopy=copies.Contains(s.Id),Status=s.Status=="not_started"&&copies.Contains(s.Id)?"draft":s.Status}).ToArray();
        return new(Today, selected, students);
    }

    public async Task<TeacherEditor> EditorAsync(Guid teacher, Guid studentId, DateOnly? date, CancellationToken ct)
    {
        var selected = SchoolDate(date);
        var now = clock.GetUtcNow().UtcDateTime;
        var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(s => s.Id == studentId
            && s.IsActive && db.StudentTeachers.Any(t => t.StudentId == s.Id && t.TeacherUserId == teacher), ct) ?? throw Unavailable();
        var note = await (from n in db.DailyUpdates.AsNoTracking()
            join author in db.Users on n.CreatedByUserId equals author.Id
            join editor in db.Users on n.UpdatedByUserId equals editor.Id
            where n.StudentId == studentId && n.UpdateDate == selected
            select new TeacherNote(n.Id, n.NoteText, n.Status, n.Version, author.FirstName + " " + author.LastName,
                editor.FirstName + " " + editor.LastName, n.CreatedAt, n.UpdatedAt, n.SharedAt, n.ReleaseAt,
                n.Status == "shared" && n.ReleaseAt != null && n.ReleaseAt <= now, DailyCareDetails.From(n))).SingleOrDefaultAsync(ct);
        if (note!=null) {
            var entity=await db.DailyUpdates.AsNoTracking().SingleAsync(n=>n.Id==note.Id,ct);
            var review=(await PortalNoteReviewService.Summaries(db,[entity],now,ct))[note.Id];
            note=note with {IsReleased=review.IsReleased,ReleaseAt=review.ReleaseAt ?? note.ReleaseAt,ReviewStatus=review.Status,
                ReviewFeedback=review.Feedback,ReviewedAt=review.ReviewedAt,ReviewedByName=review.ReviewedByName};
        }
        var copy=await db.WorkingCopies.AsNoTracking().SingleOrDefaultAsync(w=>w.StudentId==studentId&&w.UpdateDate==selected,ct);
        WorkingCopyView? working=null;
        if(copy?.State=="active") {
            var person=await db.Users.AsNoTracking().SingleAsync(u=>u.Id==copy.UpdatedByUserId,ct);
            working=new(copy.Id,copy.Version,copy.BaseNoteVersion,copy.NoteText,copy.Care(),person.FirstName+" "+person.LastName,copy.UpdatedAt);
        }
        return new(Today, selected, new(student.Id, student.FirstName, student.LastName,
            note?.Status ?? (working!=null?"draft":"not_started"), note?.Version, note?.ReleaseAt, note?.IsReleased ?? false,note?.ReviewStatus,working!=null), note,working,copy?.Version??0);
    }

    public async Task<TeacherEditor> SaveAsync(Guid teacher, Guid studentId, SaveTeacherNoteRequest input, CancellationToken ct)
    {
        var selected = SchoolDate(input.UpdateDate);
        if (input.UpdateDate is null || input.Share is null || input.NoteText is null || input.NoteText.Length > 2000
            || input.ExpectedVersion is <= 0) throw new PortalTeacherException(400, "Check the date and note (maximum 2,000 characters).");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Use the same user-before-student lock order as account deactivation. Assignment,
            // enrollment and another first save cannot change beneath this write.
            var actor = await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={teacher} FOR SHARE")
                .AsNoTracking().SingleOrDefaultAsync(ct);
            if (actor is not { IsActive: true, EmailConfirmed: true } || string.IsNullOrEmpty(actor.PasswordHash)
                || !await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                    where ur.UserId == teacher && r.NormalizedName == "TEACHER" select ur).AnyAsync(ct)) throw Unavailable();
            var student = await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={studentId} FOR UPDATE")
                .AsNoTracking().SingleOrDefaultAsync(ct);
            if (student is null || !student.IsActive || !await db.StudentTeachers.AnyAsync(
                t => t.StudentId == studentId && t.TeacherUserId == teacher, ct)) throw Unavailable();
            var note = await db.DailyUpdates.SingleOrDefaultAsync(n => n.StudentId == studentId && n.UpdateDate == selected, ct);
            if (note?.Version != input.ExpectedVersion) throw Conflict();
            if(await db.WorkingCopies.AnyAsync(w=>w.StudentId==studentId&&w.UpdateDate==selected&&w.State=="active",ct)
                || (input.Share==false && note?.SharedAt!=null))
                throw new PortalTeacherException(409,"A safe working draft is required. Update the app and compare the latest draft before saving.");
            var previouslyShared = note?.Status == DailyUpdateStatuses.Shared || note?.SharedAt != null;
            var shared = input.Share.Value;
            // An older text-only client must not erase observations saved by a newer screen.
            var care = input.Care ?? (note == null ? new DailyCareDetails() : DailyCareDetails.From(note));
            if (care.Validate(shared) is { } problem) throw new PortalTeacherException(400, problem);
            if (shared && string.IsNullOrWhiteSpace(input.NoteText) && !care.HasDetails)
                throw new PortalTeacherException(400, "Add daily observations or teacher's notes before submitting for review.");
            if (note is null)
            {
                note = new() { StudentId = studentId, UpdateDate = selected, CreatedByUserId = teacher };
                db.DailyUpdates.Add(note);
            }
            note.NoteText = input.NoteText;
            care.CopyTo(note);
            note.Status = shared ? DailyUpdateStatuses.Shared : DailyUpdateStatuses.Draft;
            note.UpdatedByUserId = teacher;
            // Existing database triggers preserve original authorship/first share and generate
            // timestamps/version. The EF model retrieves these generated values on every save.
            await db.SaveChangesAsync(ct);
            var result = await EditorAsync(teacher, studentId, selected, ct);
            await tx.CommitAsync(ct);
            if (ParentNoteShareRules.IsFirstShare(previouslyShared, shared))
            {
                try { shares.Enqueue(new(student.Id, student.FirstName, selected)); }
                catch (Exception error)
                {
                    logger.LogWarning("Parent note mail failed ({ErrorType})", error.GetType().Name);
                }
            }
            return result;
        }
        catch (DbUpdateConcurrencyException) { throw Conflict(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException p)
        {
            throw p.SqlState switch
            {
                "23505" or "40001" => Conflict(),
                "42501" => Unavailable(),
                "23514" => new PortalTeacherException(400, "Check the update fields and try again. Submitted updates need observations or teacher's notes."),
                _ => e
            };
        }
    }

    private static PortalTeacherException Unavailable() => new(404, "This student is no longer available in your assigned list. Your unsaved update has not been submitted.");
    private static PortalTeacherException Conflict() => new(409, "This note changed in another window. Your update is kept. Compare the latest saved note before saving again.");
}
