using System.ComponentModel.DataAnnotations;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record NoteReviewSummary(string Status, bool IsReleased, DateTime? ReleaseAt,
    string? Feedback, DateTime? ReviewedAt, string? ReviewedByName);
public sealed record SubmittedNoteView(Guid Id, int SourceVersion, int Version, string Decision,
    string NoteText, DailyCareDetails Care, string SubmittedByName, DateTime SubmittedAt,
    DateTime EarliestReleaseAt, DateTime? ReleaseAt, string? ReviewedByName, DateTime? ReviewedAt,
    string Feedback, bool IsBaseline);
public sealed record AdminNoteReview(Guid Id, Guid StudentId, string StudentName, DateOnly Date,
    int NoteVersion, string Status, bool IsEnrolled, bool IsReleased, bool CanReview,
    DateTimeOffset ServerTime, SubmittedNoteView? Submission, SubmittedNoteView[] History);
public sealed record ReviewNoteRequest([Required] Guid? RevisionId, [Range(1,int.MaxValue)] int ExpectedNoteVersion,
    [Range(1,int.MaxValue)] int ExpectedReviewVersion, [Required] string Decision, [StringLength(500)] string Feedback = "");

public sealed class PortalNoteReviewService(PortalDbContext db, TimeProvider clock)
{
    public static async Task<Dictionary<Guid,NoteReviewSummary>> Summaries(PortalDbContext db,
        DailyUpdate[] notes, DateTime now, CancellationToken ct)
    {
        var ids=notes.Select(n=>n.Id).ToArray();
        var revisions=await db.DailyUpdateRevisions.AsNoTracking().Where(r=>ids.Contains(r.DailyUpdateId)).ToArrayAsync(ct);
        var reviewers=revisions.Where(r=>r.ReviewedByUserId!=null).Select(r=>r.ReviewedByUserId!.Value).Distinct().ToArray();
        var people=await db.Users.AsNoTracking().Where(u=>reviewers.Contains(u.Id)).ToDictionaryAsync(u=>u.Id,u=>u.FirstName+" "+u.LastName,ct);
        return notes.ToDictionary(n=>n.Id,n=>Describe(n,revisions.Where(r=>r.DailyUpdateId==n.Id).ToArray(),people,now));
    }
    private static NoteReviewSummary Describe(DailyUpdate note, DailyUpdateRevision[] rows, Dictionary<Guid,string> people, DateTime now)
    {
        var latest=rows.OrderByDescending(r=>r.SourceVersion).FirstOrDefault();
        var released=rows.Any(r=>r.PublicationEpoch==note.PublicationEpoch && (r.Decision is "approved" or "legacy") && r.ReleaseAt<=now);
        var current=note.Status=="shared" && latest?.SourceVersion==note.Version;
        var status=!current ? "draft" : latest!.Decision switch {
            "pending"=>"awaiting_review", "changes_requested"=>"changes_requested",
            "approved"=>latest.ReleaseAt<=now ? "released" : "approved", "legacy"=>"released", _=>"draft" };
        return new(status,released,current ? latest?.ReleaseAt : null,
            latest?.Decision=="changes_requested" ? latest.Feedback : null,
            latest?.ReviewedAt,latest?.ReviewedByUserId is Guid id ? people.GetValueOrDefault(id) : null);
    }
    public async Task<AdminNoteReview> DetailAsync(Guid id, CancellationToken ct)
    {
        var note=await db.DailyUpdates.AsNoTracking().SingleOrDefaultAsync(n=>n.Id==id,ct) ?? throw Missing();
        var student=await db.Students.AsNoTracking().SingleAsync(s=>s.Id==note.StudentId,ct);
        var rows=await db.DailyUpdateRevisions.AsNoTracking().Where(r=>r.DailyUpdateId==id).OrderByDescending(r=>r.SourceVersion).ToArrayAsync(ct);
        var ids=rows.SelectMany(r=>new[]{r.SubmittedByUserId,r.ReviewedByUserId??Guid.Empty}).Distinct().ToArray();
        var names=await db.Users.AsNoTracking().Where(u=>ids.Contains(u.Id)).ToDictionaryAsync(u=>u.Id,u=>u.FirstName+" "+u.LastName,ct);
        var status=Describe(note,rows,names,clock.GetUtcNow().UtcDateTime);
        var views=rows.Select(r=> { var snapshot=r.Snapshot(); return new SubmittedNoteView(r.Id,r.SourceVersion,r.Version,r.Decision,
            snapshot.NoteText,DailyCareDetails.From(snapshot),names[r.SubmittedByUserId],r.SubmittedAt,r.EarliestReleaseAt,r.ReleaseAt,
            r.ReviewedByUserId is Guid reviewer ? names.GetValueOrDefault(reviewer) : null,r.ReviewedAt,r.Feedback,r.IsBaseline); }).ToArray();
        return new(id,student.Id,student.FirstName+" "+student.LastName,note.UpdateDate,note.Version,status.Status,student.IsActive,status.IsReleased,
            student.IsActive && status.Status=="awaiting_review",clock.GetUtcNow(),views.FirstOrDefault(),views);
    }
    public async Task<AdminNoteReview> ReviewAsync(Guid actor, Guid id, ReviewNoteRequest input, CancellationToken ct)
    {
        if (input.RevisionId==null || input.ExpectedNoteVersion<1 || input.ExpectedReviewVersion<1
            || input.Decision is not ("approved" or "changes_requested") || input.Feedback==null || input.Feedback.Length>500
            || (input.Decision=="changes_requested" && string.IsNullOrWhiteSpace(input.Feedback)))
            throw new PortalAdminException(400,"Approve the update, or explain the requested changes within 500 characters.");
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var admin=await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
            if (admin is not { IsActive:true,EmailConfirmed:true } || string.IsNullOrEmpty(admin.PasswordHash)
                || !await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==actor && r.Name=="Admin" select ur).AnyAsync(ct))
                throw new PortalAdminException(403,"Active administrator access is required.");
            var studentId=await db.DailyUpdates.Where(n=>n.Id==id).Select(n=>(Guid?)n.StudentId).SingleOrDefaultAsync(ct) ?? throw Missing();
            var student=await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={studentId} FOR UPDATE").AsNoTracking().SingleAsync(ct);
            if (!student.IsActive) throw new PortalAdminException(409,"This student has left school. No review was saved.");
            var note=await db.DailyUpdates.AsNoTracking().SingleAsync(n=>n.Id==id,ct);
            var revision=await db.DailyUpdateRevisions.FromSqlInterpolated($"SELECT * FROM daily_update_revisions WHERE id={input.RevisionId.Value} FOR UPDATE").SingleOrDefaultAsync(ct);
            if (revision==null || revision.DailyUpdateId!=id || note.Version!=input.ExpectedNoteVersion || revision.SourceVersion!=note.Version
                || revision.Version!=input.ExpectedReviewVersion || revision.Decision!="pending" || note.Status!="shared") throw Conflict();
            revision.Decision=input.Decision; revision.Feedback=input.Decision=="approved" ? "" : input.Feedback.Trim(); revision.ReviewedByUserId=actor;
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return await DetailAsync(id,ct);
        }
        catch(DbUpdateConcurrencyException) { throw Conflict(); }
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"40001"}) { throw Conflict(); }
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"42501"}) { throw new PortalAdminException(403,"Your access or the student's enrollment changed. No review was saved."); }
    }
    private static PortalAdminException Missing()=>new(404,"This daily update is unavailable.");
    private static PortalAdminException Conflict()=>new(409,"This update changed or was already reviewed. Reload and check the latest submission before deciding.");
}
