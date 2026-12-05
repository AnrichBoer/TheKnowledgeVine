using System.ComponentModel.DataAnnotations;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record SendParentMessageRequest([Required] Guid? RequestId, [Required, StringLength(500)] string Message,
    [Required] DateOnly? ExpectedTargetDate);
public sealed record ParentMessageDecision([Range(1,int.MaxValue)] int ExpectedVersion);
public sealed record ParentMessageView(Guid Id, Guid StudentId, string StudentName, string ParentName, string Message,
    DateOnly TargetDate, DateTime SentAt, string Status, bool IsOverdue, Guid? ReviewedByUserId,
    string? ReviewedByName, DateTime? ReviewedAt, DateTime? CancelledAt, int Version);
public sealed record ParentMessageWindow(DateOnly Today, DateOnly TargetDate, DateTimeOffset ServerTime,
    DateTimeOffset NextDayAt, ParentMessageView[] Notes, int OutstandingCount, int? NextOffset);
public sealed class ParentMessageException(int status,string message) : Exception(message) { public int Status { get; }=status; }

public sealed class PortalParentMessageService(PortalDbContext db,TimeProvider clock)
{
    private IQueryable<PortalUser> Ready(Guid actor,string role) => db.Users.Where(u=>u.Id==actor && u.IsActive && u.EmailConfirmed
        && u.PasswordHash!=null && u.PasswordHash!="" && (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
            where ur.UserId==actor && r.Name==role select ur).Any());
    private IQueryable<Student> Children(Guid actor) => db.Students.Where(s=>s.IsActive && Ready(actor,"Parent").Any()
        && db.ParentStudents.Any(p=>p.ParentUserId==actor && p.StudentId==s.Id));
    private IQueryable<ParentMessage> ParentNotes(Guid actor,Guid child) {
        var start=PortalSchoolTime.Date(clock.GetUtcNow()).Year;
        var utcStart=TimeZoneInfo.ConvertTimeToUtc(new DateTime(start,1,1),PortalSchoolTime.Zone);
        return db.ParentMessages.AsNoTracking().Where(n=>n.StudentId==child && n.ParentUserId==actor
            && Children(actor).Any(s=>s.Id==child) && (n.SentAt>=utcStart || n.ReviewedAt>=utcStart || n.CancelledAt>=utcStart || (n.ReviewedAt==null && n.CancelledAt==null)));
    }
    private IQueryable<ParentMessage> StaffNotes(Guid actor,bool admin) => db.ParentMessages.AsNoTracking().Where(n=>
        admin ? Ready(actor,"Admin").Any() : Ready(actor,"Teacher").Any() && db.Students.Any(s=>s.Id==n.StudentId && s.IsActive)
            && db.StudentTeachers.Any(t=>t.StudentId==n.StudentId && t.TeacherUserId==actor));
    private async Task<ParentMessageView[]> Views(IQueryable<ParentMessage> query,CancellationToken ct) {
        var today=PortalSchoolTime.Date(clock.GetUtcNow());
        return await (from n in query join s in db.Students on n.StudentId equals s.Id
            join p in db.Users on n.ParentUserId equals p.Id
            join t in db.Users on n.ReviewedByUserId equals t.Id into reviewers from t in reviewers.DefaultIfEmpty()
            select new ParentMessageView(n.Id,n.StudentId,s.FirstName+" "+s.LastName,p.FirstName+" "+p.LastName,n.Message,n.TargetDate,
                n.SentAt,n.CancelledAt!=null ? "cancelled" : n.ReviewedAt!=null ? "reviewed" : n.TargetDate>today ? "scheduled" : "awaiting_review",
                n.CancelledAt==null && n.ReviewedAt==null && n.TargetDate<today,n.ReviewedByUserId,
                t==null ? null : t.FirstName+" "+t.LastName,n.ReviewedAt,n.CancelledAt,n.Version)).ToArrayAsync(ct);
    }
    public async Task<ParentMessageWindow> ParentAsync(Guid actor,Guid child,int offset,CancellationToken ct) {
        if(!await Children(actor).AnyAsync(s=>s.Id==child,ct)) throw Missing();
        return await Page(ParentNotes(actor,child),"parent",offset,ct);
    }
    public async Task<ParentMessageWindow> StaffAsync(Guid actor,bool admin,string view,int offset,CancellationToken ct) {
        if(!await Ready(actor,admin ? "Admin" : "Teacher").AnyAsync(ct)) throw new ParentMessageException(403,"Your staff access changed. Please sign in again.");
        if(view!="outstanding" && view!="reviewed" && (!admin || view!="all" && view!="scheduled" && view!="cancelled"))
            throw new ParentMessageException(400,"Choose a valid parent-note view.");
        return await Page(StaffNotes(actor,admin),view,offset,ct);
    }
    private async Task<ParentMessageWindow> Page(IQueryable<ParentMessage> query,string view,int offset,CancellationToken ct) {
        if(offset is <0 or >50000) throw new ParentMessageException(400,"Choose a valid page.");
        var now=clock.GetUtcNow();var today=PortalSchoolTime.Date(now);
        var due=query.Where(n=>n.ReviewedAt==null && n.CancelledAt==null && n.TargetDate<=today && db.Students.Any(s=>s.Id==n.StudentId && s.IsActive));
        var outstanding=await due.CountAsync(ct);
        query=view switch {
            "outstanding"=>due,
            "reviewed"=>query.Where(n=>n.ReviewedAt!=null),
            "scheduled"=>query.Where(n=>n.ReviewedAt==null && n.CancelledAt==null && n.TargetDate>today && db.Students.Any(s=>s.Id==n.StudentId && s.IsActive)),
            "cancelled"=>query.Where(n=>n.CancelledAt!=null),
            _=>query
        };
        var ordered=view=="outstanding" ? query.OrderBy(n=>n.TargetDate).ThenBy(n=>n.SentAt).ThenBy(n=>n.Id)
            : query.OrderByDescending(n=>n.SentAt).ThenBy(n=>n.Id);
        var items=await Views(ordered.Skip(offset).Take(21),ct);
        return new(today,PortalSchoolTime.ParentNoteTarget(now),now,PortalSchoolTime.NextDay(now),items.Take(20).ToArray(),outstanding,items.Length>20 ? offset+20:null);
    }
    public async Task<ParentMessageView> SendAsync(Guid actor,Guid child,SendParentMessageRequest request,CancellationToken ct) {
        if(request.RequestId is null || request.RequestId==Guid.Empty || request.ExpectedTargetDate is null
            || string.IsNullOrWhiteSpace(request.Message) || request.Message.Length>500)
            throw new ParentMessageException(400,"Add a note of up to 500 characters and check its delivery date.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await LockAccess(actor,child,false,ct);
        // Serialise sends for the child: a retried request can never create a duplicate.
        var existing=await db.ParentMessages.AsNoTracking().SingleOrDefaultAsync(n=>n.Id==request.RequestId,ct);
        if(existing!=null) {
            if(existing.ParentUserId!=actor || existing.StudentId!=child || existing.Message!=request.Message.Trim()) throw Conflict();
            var result=(await Views(ParentNotes(actor,child).Where(n=>n.Id==existing.Id),ct)).SingleOrDefault() ?? throw Missing();
            await tx.CommitAsync(ct);return result;
        }
        if(request.ExpectedTargetDate!=PortalSchoolTime.ParentNoteTarget(clock.GetUtcNow()))
            throw new ParentMessageException(409,"The delivery date changed. Refresh the dates, check your note and send again.");
        var row=new ParentMessage {Id=request.RequestId.Value,StudentId=child,ParentUserId=actor,Message=request.Message.Trim()};
        db.ParentMessages.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:PostgresErrorCodes.UniqueViolation}) { throw Conflict(); }
        if(row.TargetDate!=request.ExpectedTargetDate) throw new ParentMessageException(409,"The school day changed. Check the refreshed delivery date before sending again.");
        var saved=(await Views(ParentNotes(actor,child).Where(n=>n.Id==row.Id),ct)).Single();
        await tx.CommitAsync(ct);return saved;
    }
    public async Task<ParentMessageView> DecideAsync(Guid actor,Guid id,int expected,bool review,CancellationToken ct) {
        if(expected<1) throw new ParentMessageException(400,"Refresh this note before continuing.");
        // Resolve only within the caller's access query; never disclose another family's IDs.
        var source=review ? StaffNotes(actor,false) : db.ParentMessages.AsNoTracking().Where(n=>n.ParentUserId==actor && Children(actor).Any(s=>s.Id==n.StudentId));
        var child=await source.Where(n=>n.Id==id).Select(n=>(Guid?)n.StudentId).SingleOrDefaultAsync(ct) ?? throw Missing();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await LockAccess(actor,child,review,ct);
        var row=await db.ParentMessages.FromSqlInterpolated($"SELECT * FROM parent_notes WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct) ?? throw Missing();
        if(review && row.ReviewedAt!=null) { var done=(await Views(StaffNotes(actor,false).Where(n=>n.Id==id),ct)).Single();await tx.CommitAsync(ct);return done; }
        if(!review && row.CancelledAt!=null) { var done=(await Views(source.Where(n=>n.Id==id),ct)).Single();await tx.CommitAsync(ct);return done; }
        if(row.Version!=expected || row.CancelledAt!=null || row.ReviewedAt!=null) throw Conflict();
        if(review && row.TargetDate>PortalSchoolTime.Date(clock.GetUtcNow())) throw new ParentMessageException(409,"This note is scheduled for a later day.");
        if(review) {row.ReviewedByUserId=actor;row.ReviewedAt=clock.GetUtcNow().UtcDateTime;}
        else row.CancelledAt=clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await db.Entry(row).ReloadAsync(ct); // Database clock is authoritative for audit timestamps.
        var result=(await Views(source.Where(n=>n.Id==id),ct)).Single();
        await tx.CommitAsync(ct);return result;
    }
    private async Task LockAccess(Guid actor,Guid child,bool teacher,CancellationToken ct) {
        await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
        var student=await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={child} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);
        if(student is not {IsActive:true} || !await Ready(actor,teacher ? "Teacher" : "Parent").AnyAsync(ct)) throw Missing();
        if(teacher) {
            if(!await db.StudentTeachers.FromSqlInterpolated($"SELECT * FROM student_teachers WHERE student_id={child} AND teacher_user_id={actor} FOR SHARE").AsNoTracking().AnyAsync(ct)) throw Missing();
        } else if(!await db.ParentStudents.FromSqlInterpolated($"SELECT * FROM parent_students WHERE student_id={child} AND parent_user_id={actor} FOR SHARE").AsNoTracking().AnyAsync(ct)) throw Missing();
    }
    private static ParentMessageException Missing()=>new(404,"This child or parent note is no longer available to your account. Refresh or contact the school.");
    private static ParentMessageException Conflict()=>new(409,"This note has already changed. Refresh to see its current status before continuing.");
}
