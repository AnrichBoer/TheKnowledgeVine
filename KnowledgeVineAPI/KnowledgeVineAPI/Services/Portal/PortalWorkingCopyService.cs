using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record WorkingCopyView(Guid Id, int Version, int? BaseNoteVersion, string NoteText,
    DailyCareDetails Care, string EditorName, DateTime SavedAt);
public sealed record SaveWorkingCopyRequest([Required] DateOnly? UpdateDate,
    [Required(AllowEmptyStrings=true),StringLength(2000)] string NoteText, [Required] DailyCareDetails? Care,
    [Required] Guid? RequestId, [Required,Range(0,int.MaxValue)] int? ExpectedDraftVersion,
    [Range(1,int.MaxValue)] int? ExpectedNoteVersion);
public sealed record WorkingCopyAction([Required] DateOnly? UpdateDate, [Required] Guid? RequestId,
    [Required,Range(1,int.MaxValue)] int? ExpectedDraftVersion, [Range(1,int.MaxValue)] int? ExpectedNoteVersion);

public sealed class PortalWorkingCopyService(PortalDbContext db, PortalTeacherService teacher, TimeProvider clock,
    IParentNoteShareQueue shares, ILogger<PortalWorkingCopyService> logger)
{
    private static PortalTeacherException Conflict() => new(409,"This draft or submission changed. Compare the latest saved update before continuing.");
    private static PortalTeacherException Missing() => new(404,"This student is no longer available to your account. Your update was not saved.");
    private DateOnly Date(DateOnly? value) => value is null || value>PortalSchoolTime.Date(clock.GetUtcNow())
        ? throw new PortalTeacherException(400,"Choose today or an earlier school date.") : value.Value;
    private static string Hash(object value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value,DailyUpdateWorkingCopy.JsonOptions))));
    private async Task Lock(Guid actor, Guid child, CancellationToken ct)
    {
        var user=await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
        if(user is not {IsActive:true,EmailConfirmed:true} || string.IsNullOrEmpty(user.PasswordHash) ||
            !await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==actor && r.Name=="Teacher" select ur).AnyAsync(ct)) throw Missing();
        var student=await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={child} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);
        if(student is not {IsActive:true} || !await db.StudentTeachers.AnyAsync(t=>t.StudentId==child&&t.TeacherUserId==actor,ct)) throw Missing();
    }
    public async Task<TeacherEditor> Save(Guid actor,Guid child,SaveWorkingCopyRequest input,CancellationToken ct)
    {
        var date=Date(input.UpdateDate);
        if(input.RequestId is null || input.RequestId==Guid.Empty || input.ExpectedDraftVersion is null or <0 || input.ExpectedNoteVersion is <=0 ||
            input.NoteText==null || input.NoteText.Length>2000 || input.Care==null) throw new PortalTeacherException(400,"Check the draft and save version.");
        if(input.Care.Validate(false) is {} problem) throw new PortalTeacherException(400,problem);
        var normalized=new DailyUpdate();input.Care.CopyTo(normalized);var care=DailyCareDetails.From(normalized);
        var hash=Hash(new{kind="save",date,input.NoteText,care,input.ExpectedDraftVersion,input.ExpectedNoteVersion});
        try {
            await using var tx=await db.Database.BeginTransactionAsync(ct);await Lock(actor,child,ct);
            var row=await db.WorkingCopies.SingleOrDefaultAsync(d=>d.StudentId==child&&d.UpdateDate==date,ct);
            if(row?.LastRequestId==input.RequestId) {
                if(row.LastRequestHash!=hash || row.UpdatedByUserId!=actor || row.State!="active") throw Conflict();
                var repeat=await teacher.EditorAsync(actor,child,date,ct);await tx.CommitAsync(ct);return repeat;
            }
            var note=await db.DailyUpdates.AsNoTracking().SingleOrDefaultAsync(n=>n.StudentId==child&&n.UpdateDate==date,ct);
            if((row?.Version??0)!=input.ExpectedDraftVersion || note?.Version!=input.ExpectedNoteVersion) throw Conflict();
            if(row==null){row=new(){StudentId=child,UpdateDate=date,CreatedByUserId=actor};db.WorkingCopies.Add(row);}
            row.State="active";row.NoteText=input.NoteText;row.CareJson=JsonSerializer.Serialize(care,DailyUpdateWorkingCopy.JsonOptions);
            row.BaseNoteVersion=note?.Version;row.UpdatedByUserId=actor;row.LastRequestId=input.RequestId.Value;row.LastRequestHash=hash;row.SubmittedNoteVersion=null;
            await db.SaveChangesAsync(ct);
            var result=await teacher.EditorAsync(actor,child,date,ct);await tx.CommitAsync(ct);return result;
        } catch(DbUpdateConcurrencyException){throw Conflict();}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"40001" or "23505"}){throw Conflict();}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"42501"}){throw Missing();}
    }
    public async Task<TeacherEditor> Act(Guid actor,Guid child,WorkingCopyAction input,bool submit,CancellationToken ct)
    {
        var date=Date(input.UpdateDate);
        if(input.RequestId is null || input.RequestId==Guid.Empty || input.ExpectedDraftVersion is null or <1 || input.ExpectedNoteVersion is <=0)
            throw new PortalTeacherException(400,"Check the saved draft version before continuing.");
        var hash=Hash(new{kind=submit?"submit":"discard",date,input.ExpectedDraftVersion,input.ExpectedNoteVersion});
        try {
            await using var tx=await db.Database.BeginTransactionAsync(ct);await Lock(actor,child,ct);
            var row=await db.WorkingCopies.SingleOrDefaultAsync(d=>d.StudentId==child&&d.UpdateDate==date,ct) ?? throw Conflict();
            var note=await db.DailyUpdates.SingleOrDefaultAsync(n=>n.StudentId==child&&n.UpdateDate==date,ct);
            if(row.LastRequestId==input.RequestId) {
                if(row.LastRequestHash!=hash || row.UpdatedByUserId!=actor || (submit && row.SubmittedNoteVersion!=note?.Version))throw Conflict();
                var repeat=await teacher.EditorAsync(actor,child,date,ct);await tx.CommitAsync(ct);return repeat;
            }
            if(row.State!="active" || row.Version!=input.ExpectedDraftVersion || note?.Version!=input.ExpectedNoteVersion || (submit && row.BaseNoteVersion!=note?.Version))throw Conflict();
            var text=row.NoteText;var care=row.Care();
            if(submit && (care.Validate(true) is {} || string.IsNullOrWhiteSpace(text)&&!care.HasDetails))
                throw new PortalTeacherException(400,care.Validate(true)??"Add observations or teacher's notes before submitting.");
            // Consume first inside the transaction; a DB guard prevents legacy writers bypassing active copies.
            row.State=submit?"submitted":"discarded";row.NoteText="";row.CareJson="{}";row.UpdatedByUserId=actor;
            row.LastRequestId=input.RequestId.Value;row.LastRequestHash=hash;
            await db.SaveChangesAsync(ct);
            var previouslyShared = false;
            if(submit) {
                previouslyShared = note?.Status == DailyUpdateStatuses.Shared || note?.SharedAt != null;
                if(note==null){note=new(){StudentId=child,UpdateDate=date,CreatedByUserId=actor};db.DailyUpdates.Add(note);}
                note.NoteText=text;care.CopyTo(note);note.Status=DailyUpdateStatuses.Shared;note.UpdatedByUserId=actor;
                await db.SaveChangesAsync(ct);row.SubmittedNoteVersion=note.Version;await db.SaveChangesAsync(ct);
            }
            var result=await teacher.EditorAsync(actor,child,date,ct);await tx.CommitAsync(ct);
            if(submit && ParentNoteShareRules.IsFirstShare(previouslyShared, true))
            {
                try
                {
                    var name=await db.Students.AsNoTracking().Where(s=>s.Id==child).Select(s=>s.FirstName).SingleAsync(CancellationToken.None);
                    shares.Enqueue(new(child, name, date));
                }
                catch(Exception error) { logger.LogWarning("Parent note mail failed ({ErrorType})", error.GetType().Name); }
            }
            return result;
        }catch(DbUpdateConcurrencyException){throw Conflict();}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"40001" or "23505"}){throw Conflict();}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"42501"}){throw Missing();}
    }
}
