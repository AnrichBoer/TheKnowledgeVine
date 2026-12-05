using KnowledgeVineAPI.Data;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record AdminToday(DateOnly Date,DateTimeOffset ServerTime,int NotesAwaitingReview,int PhotosAwaitingReview,
    int ParentNotesOutstanding,int ParentsAwaitingSetup,int TeacherOutstanding,int Approved,int Released,int Students);
public sealed class PortalTodayService(PortalDbContext db,PortalAdminNoteService notes,TimeProvider clock)
{
    public async Task<AdminToday> Read(CancellationToken ct)
    {
        var now=clock.GetUtcNow();var today=PortalSchoolTime.Date(now);var week=PortalSchoolTime.WeekStart(now);
        var overview=await notes.OverviewAsync(today,ct);
        var photos=await db.PhotoPosts.CountAsync(p=>p.WeekStart==week&&p.Status=="pending"&&p.ExpiresAt>now.UtcDateTime,ct);
        var messages=await db.ParentMessages.CountAsync(n=>n.ReviewedAt==null&&n.CancelledAt==null&&n.TargetDate<=today&&db.Students.Any(s=>s.Id==n.StudentId&&s.IsActive),ct);
        var pending=await db.Users.CountAsync(u=>u.IsActive&&(!u.EmailConfirmed||u.PasswordHash==null||u.PasswordHash=="")&&
            (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==u.Id&&r.Name=="Parent" select ur).Any(),ct);
        return new(today,now,overview.AwaitingReview,photos,messages,pending,overview.Outstanding,overview.Approved,overview.Released,overview.Total);
    }
}
