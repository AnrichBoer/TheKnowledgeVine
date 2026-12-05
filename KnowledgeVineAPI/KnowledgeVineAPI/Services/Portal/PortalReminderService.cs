using System.ComponentModel.DataAnnotations;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record ReminderView(Guid Id, DateOnly WeekStart, DateOnly WeekEnd, DateTimeOffset ExpiresAt,
    string Title, string Message, DateTime PostedAt, DateTime UpdatedAt, DateTime? RemovedAt, int Version);
public sealed record ReminderWindow(DateOnly WeekStart, DateOnly WeekEnd, DateTimeOffset ExpiresAt,
    DateTimeOffset ServerTime, ReminderView? Reminder);
public sealed record SaveReminderRequest([Required] DateOnly? WeekStart, [Required, StringLength(120)] string Title,
    [Required, StringLength(1000)] string Message, [Range(1,int.MaxValue)] int? ExpectedVersion);
public sealed record RemoveReminderRequest([Required] DateOnly? WeekStart, [Range(1,int.MaxValue)] int ExpectedVersion);

public sealed class PortalReminderService(PortalDbContext db, TimeProvider clock)
{
    private static ReminderView View(WeeklyReminder row) => new(row.Id, row.WeekStart, row.WeekStart.AddDays(6),
        PortalSchoolTime.WeekExpiry(row.WeekStart), row.Title, row.Message, row.PostedAt, row.UpdatedAt, row.RemovedAt, row.Version);
    public async Task<ReminderWindow> CurrentAsync(bool admin, CancellationToken ct)
    {
        var now=clock.GetUtcNow(); var week=PortalSchoolTime.WeekStart(now);
        var row=await db.WeeklyReminders.AsNoTracking().SingleOrDefaultAsync(r=>r.WeekStart==week && (admin || r.RemovedAt==null),ct);
        return new(week,week.AddDays(6),PortalSchoolTime.WeekExpiry(week),now,row==null ? null : View(row));
    }
    public Task<ReminderWindow> SaveAsync(Guid actor, SaveReminderRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length>120 || string.IsNullOrWhiteSpace(request.Message)
            || request.Message.Length>1000 || request.ExpectedVersion is <=0)
            throw new PortalAdminException(400,"Add a title (up to 120 characters) and message (up to 1,000 characters).");
        return Change(actor,request.WeekStart,request.ExpectedVersion,request,false,ct);
    }
    public Task<ReminderWindow> RemoveAsync(Guid actor, RemoveReminderRequest request, CancellationToken ct)
        => Change(actor,request.WeekStart,request.ExpectedVersion,null,true,ct);
    private async Task<ReminderWindow> Change(Guid actor, DateOnly? week, int? expected, SaveReminderRequest? input, bool remove, CancellationToken ct)
    {
        if (week==null || week!=PortalSchoolTime.WeekStart(clock.GetUtcNow()))
            throw new PortalAdminException(409,"The school week changed. Copy your draft, then reload this week's reminder.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Match account-state changes' user-before-content lock order.
        var user=await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
        if (user is not { IsActive:true, EmailConfirmed:true } || string.IsNullOrEmpty(user.PasswordHash)
            || !await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==actor && r.Name=="Admin" select ur).AnyAsync(ct))
            throw new PortalAdminException(403,"Administrator access is required.");
        var row=await db.WeeklyReminders.FromSqlInterpolated($"SELECT * FROM weekly_reminders WHERE week_start={week.Value} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (row?.Version!=expected || (remove && row==null)) throw Conflict();
        if (row==null) { row=new() { WeekStart=week.Value, CreatedByUserId=actor }; db.WeeklyReminders.Add(row); }
        row.UpdatedByUserId=actor;
        if (input!=null) { row.Title=input.Title.Trim(); row.Message=input.Message.Trim(); }
        row.RemovedAt=remove ? clock.GetUtcNow().UtcDateTime : null;
        try
        {
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException) { throw Conflict(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState:PostgresErrorCodes.UniqueViolation }) { throw Conflict(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState:PostgresErrorCodes.CheckViolation })
        { throw new PortalAdminException(409,"The school week or reminder changed. Copy your draft, then reload before saving."); }
        return await CurrentAsync(true,ct);
    }
    private static PortalAdminException Conflict() => new(409,"This week's reminder changed. Copy your draft, then reload before saving.");
}
