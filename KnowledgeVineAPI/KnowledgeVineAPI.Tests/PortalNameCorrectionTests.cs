using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public class PortalNameCorrectionTests
{
    private static async Task Login(AuthFixture t, PortalUser user)
    { Assert.Equal(HttpStatusCode.OK, (await t.Login(user)).StatusCode); await t.Csrf(); }
    private static async Task<AdminDirectory> Directory(AuthFixture t)
        => (await t.Client.GetFromJsonAsync<AdminDirectory>("/portal/admin/directory"))!;
    private static async Task<AdminStudent> Child(AuthFixture t, bool active = true)
    {
        var r = await t.Client.PostAsJsonAsync("/portal/admin/students",
            new SaveStudentRequest("Fictional", "Child", t.Teacher.Id, active, [t.Parent.Id], null, []));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<AdminStudent>())!;
    }
    private static string AccountUrl(Guid id) => $"/portal/admin/accounts/{id}/details";
    private static string StudentUrl(Guid id) => $"/portal/admin/students/{id}/details";
    private static async Task<PortalUser> User(AuthFixture t, Guid id)
    {
        await using var scope = t.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PortalDbContext>().Users.AsNoTracking().SingleAsync(x => x.Id == id);
    }
    private static async Task<PortalProfileChange[]> History(AuthFixture t)
    {
        await using var scope = t.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PortalDbContext>().ProfileChanges.AsNoTracking().ToArrayAsync();
    }

    [PortalBootstrapFact]
    public async Task OnlyAdminsWithCsrfCanCorrectNames()
    {
        await using var t = await AuthFixture.Create();
        var account = new SaveAccountDetailsRequest("Correct", "Parent", t.Parent.ConcurrencyStamp!);
        var student = new SaveStudentDetailsRequest("Correct", "Child", DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.Unauthorized, (await t.Client.PutAsJsonAsync(AccountUrl(t.Parent.Id), account)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await t.Client.PutAsJsonAsync(StudentUrl(Guid.NewGuid()), student)).StatusCode);
        foreach (var user in new[] { t.Parent, t.Teacher })
        {
            await Login(t, user);
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Client.PutAsJsonAsync(AccountUrl(t.Parent.Id), account)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Client.PutAsJsonAsync(StudentUrl(Guid.NewGuid()), student)).StatusCode);
            await t.SignOut();
        }
        await Login(t, t.Admin); t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(AccountUrl(t.Parent.Id), account)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(StudentUrl(Guid.NewGuid()), student)).StatusCode);
        Assert.Empty(await History(t));
    }

    [PortalBootstrapFact]
    public async Task ParentCorrectionPreservesIdentityPasswordAccessAndChildrenAndRecordsTheActualActor()
    {
        await using var t = await AuthFixture.Create(); await Login(t, t.Admin);
        var child = await Child(t); var before = await User(t, t.Parent.Id);
        var a = (await Directory(t)).Accounts.Single(a => a.Id == t.Parent.Id);
        var response = await t.Client.PutAsJsonAsync(AccountUrl(a.Id), new {
            firstName = "  Corrected  ", lastName = "  O'Neill  ", version = a.Version,
            email = "other@example.test", password = "Changed-password", isActive = false, roles = new[] { "Admin" }, studentIds = Array.Empty<Guid>(), actorUserId = t.Teacher.Id
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        var saved = (await response.Content.ReadFromJsonAsync<AdminAccount>())!; var after = await User(t, a.Id);
        Assert.Equal(a.Id, saved.Id); Assert.Equal("Corrected", saved.FirstName); Assert.Equal("O'Neill", saved.LastName);
        Assert.Equal(a.Email, saved.Email); Assert.Equal(a.IsActive, saved.IsActive); Assert.Equal(a.IsReady, saved.IsReady);
        Assert.Equal(a.Roles, saved.Roles); Assert.Equal(a.StudentIds, saved.StudentIds); Assert.Contains(child.Id, saved.StudentIds);
        Assert.Equal(before.PasswordHash, after.PasswordHash); Assert.Equal(before.SecurityStamp, after.SecurityStamp);
        Assert.Equal(before.EmailConfirmed, after.EmailConfirmed); Assert.Equal(before.UserName, after.UserName);
        Assert.Equal(before.NormalizedEmail, after.NormalizedEmail); Assert.Equal(before.NormalizedUserName, after.NormalizedUserName);
        Assert.NotEqual(a.Version, saved.Version);
        var change = Assert.Single(await History(t)); Assert.Equal(t.Admin.Id, change.ActorUserId);
        Assert.Equal(a.Id, change.UserId); Assert.Null(change.StudentId); Assert.Equal(before.FirstName, change.BeforeFirstName);
        Assert.Equal("Corrected", change.AfterFirstName); Assert.Equal("O'Neill", change.AfterLastName); Assert.NotEqual(default, change.ChangedAt);
        Assert.Empty(t.Factory.Mail.Messages);
        Assert.Equal(HttpStatusCode.Conflict, (await t.Client.PutAsJsonAsync(AccountUrl(a.Id), new SaveAccountDetailsRequest("Stale", "Edit", a.Version))).StatusCode);
        Assert.Single(await History(t));
        await t.SignOut(); Assert.Equal(HttpStatusCode.OK, (await t.Login(t.Parent)).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task PendingParentCanCorrectNamesWithoutInvalidatingTheirInvitationOrSendingAnotherEmail()
    {
        await using var t = await AuthFixture.Create(); await Login(t, t.Admin);
        var response = await t.Client.PostAsJsonAsync("/portal/admin/accounts", new CreateAccountRequest("Typo", "Parent", Guid.NewGuid()+"@example.test", "Parent", []));
        var invitation = (await response.Content.ReadFromJsonAsync<AccountInvitationResult>())!;
        var message = Assert.Single(t.Factory.Mail.Messages);
        response = await t.Client.PutAsJsonAsync(AccountUrl(invitation.Account.Id), new SaveAccountDetailsRequest("Correct", "Parent", invitation.Account.Version));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Single(t.Factory.Mail.Messages);
        Assert.Equal(HttpStatusCode.OK, (await t.Complete(message, true)).StatusCode);
        Assert.True((await User(t, invitation.Account.Id)).EmailConfirmed);
    }

    [PortalBootstrapTheory]
    [InlineData("", "Parent")]
    [InlineData("   ", "Parent")]
    [InlineData("Correct", "   ")]
    public async Task InvalidNamesDoNotChangeTheRecordOrCreateHistory(string first, string last)
    {
        await using var t = await AuthFixture.Create(); await Login(t, t.Admin); var child = await Child(t);
        var a = (await Directory(t)).Accounts.Single(a => a.Id == t.Parent.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(AccountUrl(a.Id), new SaveAccountDetailsRequest(first, last, a.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(StudentUrl(child.Id), new SaveStudentDetailsRequest(first, last, child.UpdatedAt))).StatusCode);
        Assert.Equal(a.FirstName, (await User(t, a.Id)).FirstName); Assert.Empty(await History(t));
    }

    [PortalBootstrapFact]
    public async Task LongNamesMissingVersionsAndWrongAccountTypesAreRejected()
    {
        await using var t = await AuthFixture.Create(); await Login(t, t.Admin); var child = await Child(t);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(AccountUrl(t.Parent.Id), new { firstName = new string('x',101), lastName = "Parent", version = t.Parent.ConcurrencyStamp })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(AccountUrl(t.Parent.Id), new { firstName = "Correct", lastName = "Parent" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(StudentUrl(child.Id), new { firstName = "Correct", lastName = "Child" })).StatusCode);
        foreach (var user in new[] { t.Admin, t.Teacher })
            Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(AccountUrl(user.Id), new SaveAccountDetailsRequest("Correct", "Name", user.ConcurrencyStamp!))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await t.Client.PutAsJsonAsync(AccountUrl(Guid.NewGuid()), new SaveAccountDetailsRequest("Correct", "Parent", "missing"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await t.Client.PutAsJsonAsync(StudentUrl(Guid.NewGuid()), new SaveStudentDetailsRequest("Correct", "Child", child.UpdatedAt))).StatusCode);
        Assert.Empty(await History(t));
    }

    [PortalBootstrapFact]
    public async Task StudentCorrectionPreservesAssignmentsFamilyAndSubmittedNoteHistory()
    {
        await using var t = await AuthFixture.Create(); await Login(t, t.Admin); var child = await Child(t);
        await Login(t, t.Teacher);
        var noteResponse = await t.Client.PutAsJsonAsync($"/portal/teacher/students/{child.Id}/note",
            new SaveTeacherNoteRequest(DateOnly.FromDateTime(t.Factory.Clock.GetUtcNow().AddHours(2).DateTime), "An existing school update.", true, null));
        Assert.Equal(HttpStatusCode.OK, noteResponse.StatusCode);
        await Login(t, t.Admin);
        string notesBefore;
        await using (var scope = t.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            notesBefore = JsonSerializer.Serialize(new { notes = await db.DailyUpdates.AsNoTracking().ToArrayAsync(), revisions = await db.DailyUpdateRevisions.AsNoTracking().ToArrayAsync() });
        }
        var response = await t.Client.PutAsJsonAsync(StudentUrl(child.Id), new { firstName = "  Corrected  ", lastName = "Student", expectedUpdatedAt = child.UpdatedAt, isActive = false, parentIds = Array.Empty<Guid>(), teacherUserIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<AdminStudent>())!;
        Assert.Equal(child.Id, saved.Id); Assert.Equal("Corrected", saved.FirstName); Assert.True(saved.IsActive);
        Assert.Equal(child.ParentIds, saved.ParentIds); Assert.Equal(child.TeacherUserIds, saved.TeacherUserIds);
        Assert.NotEqual(child.UpdatedAt, saved.UpdatedAt);
        await using (var scope = t.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            Assert.Equal(notesBefore, JsonSerializer.Serialize(new { notes = await db.DailyUpdates.AsNoTracking().ToArrayAsync(), revisions = await db.DailyUpdateRevisions.AsNoTracking().ToArrayAsync() }));
        }
        var change = Assert.Single(await History(t)); Assert.Equal(child.Id, change.StudentId); Assert.Null(change.UserId);
        Assert.Equal(t.Admin.Id, change.ActorUserId);
        Assert.Equal(HttpStatusCode.Conflict, (await t.Client.PutAsJsonAsync(StudentUrl(child.Id), new SaveStudentDetailsRequest("Stale", "Child", child.UpdatedAt))).StatusCode);
        Assert.Single(await History(t)); Assert.Empty(t.Factory.Mail.Messages);
    }

    [PortalBootstrapFact]
    public async Task InactiveRecordsCanBeCorrectedAndUnchangedNamesDoNotCreateHistory()
    {
        await using var t = await AuthFixture.Create(); await Login(t,t.Admin); var child = await Child(t, false);
        var a = (await Directory(t)).Accounts.Single(a => a.Id == t.Parent.Id);
        Assert.Equal(HttpStatusCode.OK, (await t.Client.PutAsJsonAsync(AccountUrl(a.Id), new SaveAccountDetailsRequest("  "+a.FirstName+" ", a.LastName, a.Version))).StatusCode);
        Assert.Empty(await History(t)); Assert.Equal(a.Version, (await Directory(t)).Accounts.Single(x=>x.Id==a.Id).Version);
        await t.Client.PutAsJsonAsync($"/portal/admin/accounts/{a.Id}/state", new AccountStateRequest(a.Version, false));
        a = (await Directory(t)).Accounts.Single(x=>x.Id==a.Id);
        var r = await t.Client.PutAsJsonAsync(AccountUrl(a.Id), new SaveAccountDetailsRequest("Corrected", "Parent", a.Version));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); Assert.False((await r.Content.ReadFromJsonAsync<AdminAccount>())!.IsActive);
        r = await t.Client.PutAsJsonAsync(StudentUrl(child.Id), new SaveStudentDetailsRequest("Corrected", "Student", child.UpdatedAt));
        Assert.Equal(HttpStatusCode.OK,r.StatusCode); Assert.False((await r.Content.ReadFromJsonAsync<AdminStudent>())!.IsActive);
        Assert.Equal(2,(await History(t)).Length);
    }

    [PortalBootstrapFact]
    public async Task AuditFailureRollsBackTheNameChange()
    {
        await using var t = await AuthFixture.Create(); var before = await User(t,t.Parent.Id);
        await using (var scope = t.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE pg_temp.profile_changes ADD CONSTRAINT reject_history CHECK (false)");
            var admin = scope.ServiceProvider.GetRequiredService<PortalAdminService>();
            await Assert.ThrowsAsync<DbUpdateException>(() => admin.SaveAccountDetailsAsync(t.Admin.Id,t.Parent.Id,new("Corrected","Parent",before.ConcurrencyStamp!),default));
        }
        var after = await User(t,t.Parent.Id); Assert.Equal(before.FirstName,after.FirstName);
        Assert.Equal(before.ConcurrencyStamp,after.ConcurrencyStamp); Assert.Empty(await History(t));
    }

    [PortalPostgresFact]
    public async Task RuntimeAuditHistoryCannotBeEditedOrDeleted()
    {
        await using var db = await PortalPostgresFixture.Create();
        Assert.False(await db.Scalar<bool>("SELECT has_table_privilege(current_user,'public.profile_changes','UPDATE')"));
        Assert.False(await db.Scalar<bool>("SELECT has_table_privilege(current_user,'public.profile_changes','DELETE')"));
        Assert.True(await db.Scalar<bool>("SELECT has_table_privilege(current_user,'public.profile_changes','INSERT')"));
        await db.Execute("UPDATE public.users SET first_name='Corrected' WHERE id=@id",("id",db.Parent.Id));
        await db.Execute("INSERT INTO public.profile_changes(id,actor_user_id,user_id,before_first_name,before_last_name,after_first_name,after_last_name) VALUES(@id,@actor,@parent,'Parent','Integration','Corrected','Integration')",("id",Guid.NewGuid()),("actor",db.Admin.Id),("parent",db.Parent.Id));
        await db.ExpectFailure("42501",()=>db.Execute("DELETE FROM public.profile_changes WHERE user_id=@id",("id",db.Parent.Id)));
    }
}
