using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public class PortalDailyImprovementsTests
{
    private const string SecondPassword = "Fictional-Second-Teacher-42!";
    private static string Note(Guid id) => $"/portal/teacher/students/{id}/note";
    private static string Feed(Guid id) => $"/portal/parent/children/{id}/updates";
    private static async Task Login(AuthFixture t, PortalUser user)
    {
        var response = await t.Login(user, user.Id == t.Pending.Id ? SecondPassword : "Fictional-Portal-Password-42!");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); await t.Csrf();
    }
    private static void At(AuthFixture t, int hour, int minute = 0, int second = 0)
    {
        var day = t.Factory.Clock.GetUtcNow();
        t.Factory.Clock.Set(new DateTimeOffset(day.Year, day.Month, day.Day, hour, minute, second, TimeSpan.Zero));
    }
    private static async Task ReadySecond(AuthFixture t) => await t.ChangeUser(t.Pending.Id, async (users, user) => {
        Assert.True((await users.AddPasswordAsync(user, SecondPassword)).Succeeded);
        user.EmailConfirmed = true; user.FirstName = "Second"; Assert.True((await users.UpdateAsync(user)).Succeeded);
    });
    private static async Task<AdminStudent> Child(AuthFixture t, string first, params Guid[] teachers)
    {
        var response = await t.Client.PostAsJsonAsync("/portal/admin/students", new SaveStudentRequest(
            first, "Fictional", null, true, [t.Parent.Id], null, [], teachers));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AdminStudent>())!;
    }
    private static async Task<TeacherNote> Save(AuthFixture t, Guid child, bool share, int? version = null,
        string text = "A fictional daily discovery.", DateOnly? date = null)
    {
        var response = await t.Client.PutAsJsonAsync(Note(child), new SaveTeacherNoteRequest(
            date ?? PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()), text, share, version));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<TeacherEditor>())!.Note!;
    }
    private static async Task<AdminStudent> Current(AuthFixture t, Guid id)
        => (await t.Client.GetFromJsonAsync<AdminDirectory>("/portal/admin/directory"))!.Students.Single(s => s.Id == id);
    private static SaveStudentRequest Edit(AdminStudent student, params Guid[] teachers) => new(
        student.FirstName, student.LastName, null, student.IsActive, student.ParentIds, student.UpdatedAt, student.ParentIds, teachers);
    private static async Task<long> SqlFeed(AuthFixture t, Guid child)
    {
        await using var scope = t.Factory.Services.CreateAsyncScope();
        var connection = (NpgsqlConnection)scope.ServiceProvider.GetRequiredService<PortalDbContext>().Database.GetDbConnection();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_temp.portal_parent_updates(@parent,@child)", connection);
        command.Parameters.AddWithValue("parent", t.Parent.Id); command.Parameters.AddWithValue("child", child);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    [PortalBootstrapFact]
    public async Task ParentFeedDirectReadSqlAndAdminOverviewAgreeAtExactly1600()
    {
        await using var t = await AuthFixture.Create(); At(t, 13, 59); await Login(t, t.Admin);
        var empty = await Child(t, "Empty", t.Teacher.Id); var draft = await Child(t, "Draft", t.Teacher.Id);
        var shared = await Child(t, "Submitted", t.Teacher.Id);
        await Login(t, t.Teacher); await Save(t, draft.Id, false); var note = await Save(t, shared.Id, true); await t.ApproveNote(note.Id);
        Assert.False(note.IsReleased); Assert.Equal(14, note.ReleaseAt!.Value.Hour); Assert.Equal(0, note.ReleaseAt.Value.Minute);
        await Login(t, t.Parent);
        Assert.Empty((await t.Client.GetFromJsonAsync<ParentFeed>(Feed(shared.Id)))!.Notes);
        Assert.Equal(HttpStatusCode.NotFound, (await t.Client.GetAsync($"{Feed(shared.Id)}/{note.Id}")).StatusCode);
        Assert.Equal(0, await SqlFeed(t, shared.Id));
        await Login(t, t.Admin);
        var before = (await t.Client.GetFromJsonAsync<AdminNoteOverview>("/portal/admin/daily-notes"))!;
        Assert.Equal(3, before.Total); Assert.Equal(1, before.Submitted); Assert.Equal(2, before.Outstanding); Assert.Equal(0, before.Released);
        Assert.Equal("approved", before.Students.Single(s => s.StudentId == shared.Id).Status);
        Assert.Equal("draft", before.Students.Single(s => s.StudentId == draft.Id).Status);
        Assert.Equal("not_started", before.Students.Single(s => s.StudentId == empty.Id).Status);
        At(t, 14); await Login(t, t.Parent);
        var visible = Assert.Single((await t.Client.GetFromJsonAsync<ParentFeed>(Feed(shared.Id)))!.Notes);
        Assert.Equal(note.Id, visible.Id); Assert.Equal(note.ReleaseAt, visible.SharedAt); Assert.Equal(1, await SqlFeed(t, shared.Id));
        Assert.Equal(HttpStatusCode.OK, (await t.Client.GetAsync($"{Feed(shared.Id)}/{note.Id}")).StatusCode);
        await Login(t, t.Admin);
        var after = (await t.Client.GetFromJsonAsync<AdminNoteOverview>("/portal/admin/daily-notes"))!;
        Assert.Equal(1, after.Released); Assert.Equal(2, after.Outstanding);
        Assert.Equal("released", after.Students.Single(s => s.StudentId == shared.Id).Status);
    }

    [PortalBootstrapFact]
    public async Task BackdatedSubmissionWaitsUntilSubmissionDay1600AndPendingCorrectionsKeepThatTime()
    {
        await using var t = await AuthFixture.Create(); At(t, 13, 30); await Login(t, t.Admin);
        var child = await Child(t, "Backdated", t.Teacher.Id); var yesterday = PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()).AddDays(-1);
        await Login(t, t.Teacher); var original = await Save(t, child.Id, true, date: yesterday);
        At(t, 13, 45); var corrected = await Save(t, child.Id, true, original.Version, "Corrected before release.", yesterday);
        Assert.True(corrected.ReleaseAt >= original.ReleaseAt); Assert.Equal(original.SharedAt, corrected.SharedAt); Assert.False(corrected.IsReleased); await t.ApproveNote(corrected.Id);
        await Login(t, t.Parent); Assert.Empty((await t.Client.GetFromJsonAsync<ParentFeed>(Feed(child.Id)))!.Notes);
        At(t, 14); await Login(t, t.Parent);
        var visible = Assert.Single((await t.Client.GetFromJsonAsync<ParentFeed>(Feed(child.Id)))!.Notes);
        Assert.Equal("Corrected before release.", visible.NoteText); Assert.False(visible.IsEdited);
    }

    [PortalBootstrapFact]
    public async Task TwoAssignedTeachersShareOneNoteAndConflictingCorrectionsKeepAuthorshipAndRelease()
    {
        await using var t = await AuthFixture.Create(); At(t, 14, 1); await ReadySecond(t); await Login(t, t.Admin);
        var child = await Child(t, "Shared classroom", t.Teacher.Id, t.Pending.Id);
        Assert.Equal(2, child.TeacherUserIds.Length);
        await Login(t, t.Teacher); var original = await Save(t, child.Id, true); Assert.False(original.IsReleased); await t.ApproveNote(original.Id);
        Assert.Equal(original.SharedAt, original.ReleaseAt);
        await Login(t, t.Pending);
        Assert.Equal(child.Id, Assert.Single((await t.Client.GetFromJsonAsync<TeacherWorklist>("/portal/teacher/students"))!.Students).Id);
        var loaded = (await t.Client.GetFromJsonAsync<TeacherEditor>(Note(child.Id)))!.Note!; Assert.Equal(original.Id, loaded.Id);
        t.Factory.Clock.Advance(TimeSpan.FromSeconds(1)); var corrected = await Save(t, child.Id, true, loaded.Version, "Cover teacher's correction.");
        Assert.True(corrected.IsReleased); Assert.Equal(original.AuthorName, corrected.AuthorName); Assert.Contains("Second", corrected.EditorName);
        Assert.True(corrected.ReleaseAt >= original.ReleaseAt); Assert.Equal(original.SharedAt, corrected.SharedAt);
        await Login(t, t.Teacher);
        var stale = await t.Client.PutAsJsonAsync(Note(child.Id), new SaveTeacherNoteRequest(PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()), "Stale overwrite", true, original.Version));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await t.ApproveNote(corrected.Id);
        await Login(t, t.Parent); Assert.Equal(corrected.NoteText, Assert.Single((await t.Client.GetFromJsonAsync<ParentFeed>(Feed(child.Id)))!.Notes).NoteText);
        await using var scope = t.Factory.Services.CreateAsyncScope(); Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<PortalDbContext>().DailyUpdates.CountAsync());
    }

    [PortalBootstrapFact]
    public async Task RemovingOneAssignmentAndDeactivatingAnotherTeacherPreserveOtherTeachers()
    {
        await using var t = await AuthFixture.Create(); await ReadySecond(t); await Login(t, t.Admin);
        var child = await Child(t, "Shared", t.Teacher.Id, t.Pending.Id);
        var retained = await Child(t, "Retained", t.Teacher.Id, t.Pending.Id);
        Assert.Equal(HttpStatusCode.OK, (await t.Client.PutAsJsonAsync($"/portal/admin/students/{child.Id}", Edit(child, t.Pending.Id))).StatusCode);
        // A concurrent edit using the older student timestamp cannot remove the remaining assignment.
        Assert.Equal(HttpStatusCode.Conflict, (await t.Client.PutAsJsonAsync($"/portal/admin/students/{child.Id}", Edit(child))).StatusCode);
        await Login(t, t.Teacher);
        Assert.Equal(HttpStatusCode.NotFound, (await t.Client.GetAsync(Note(child.Id))).StatusCode);
        Assert.Equal(retained.Id, Assert.Single((await t.Client.GetFromJsonAsync<TeacherWorklist>("/portal/teacher/students"))!.Students).Id);
        await Login(t, t.Pending); await Save(t, child.Id, false);
        await Login(t, t.Admin); var directory = (await t.Client.GetFromJsonAsync<AdminDirectory>("/portal/admin/directory"))!;
        var account = directory.Accounts.Single(a => a.Id == t.Pending.Id);
        Assert.Equal(HttpStatusCode.OK, (await t.Client.PutAsJsonAsync($"/portal/admin/accounts/{account.Id}/state", new AccountStateRequest(account.Version, false))).StatusCode);
        Assert.Empty((await Current(t, child.Id)).TeacherUserIds);
        Assert.Equal(new[] { t.Teacher.Id }, (await Current(t, retained.Id)).TeacherUserIds);
        await Login(t, t.Teacher); Assert.Equal(HttpStatusCode.OK, (await t.Client.GetAsync(Note(retained.Id))).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task MultipleAssignmentsRequireReadyTeachersAndStaleClientsCannotDropOtherAssignments()
    {
        await using var t = await AuthFixture.Create(); await Login(t, t.Admin);
        var child = await Child(t, "Atomic", t.Teacher.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync($"/portal/admin/students/{child.Id}", Edit(child, t.Teacher.Id, t.Pending.Id))).StatusCode);
        Assert.Equal(new[] { t.Teacher.Id }, (await Current(t, child.Id)).TeacherUserIds);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync($"/portal/admin/students/{child.Id}", Edit(child, t.Parent.Id))).StatusCode);
        await ReadySecond(t);
        Assert.Equal(HttpStatusCode.OK, (await t.Client.PutAsJsonAsync($"/portal/admin/students/{child.Id}", Edit(child, t.Teacher.Id, t.Pending.Id, t.Teacher.Id))).StatusCode);
        var current = await Current(t, child.Id); Assert.Equal(2, current.TeacherUserIds.Length);
        var legacy = new SaveStudentRequest(current.FirstName, current.LastName, current.TeacherUserId, true, current.ParentIds, current.UpdatedAt, current.ParentIds);
        Assert.Equal(HttpStatusCode.Conflict, (await t.Client.PutAsJsonAsync($"/portal/admin/students/{child.Id}", legacy)).StatusCode);
        Assert.Equal(2, (await Current(t, child.Id)).TeacherUserIds.Length);
    }

    [PortalBootstrapFact]
    public async Task AdminOverviewIsPrivateRoleProtectedAndDoesNotExposeNoteText()
    {
        await using var t = await AuthFixture.Create();
        Assert.Equal(HttpStatusCode.Unauthorized, (await t.Client.GetAsync("/portal/admin/daily-notes")).StatusCode);
        foreach (var user in new[] { t.Teacher, t.Parent }) { await Login(t, user); Assert.Equal(HttpStatusCode.Forbidden, (await t.Client.GetAsync("/portal/admin/daily-notes")).StatusCode); }
        await Login(t, t.Admin); var child = await Child(t, "Overview", t.Teacher.Id);
        await Login(t, t.Teacher); await Save(t, child.Id, false, text: "PRIVATE_NOTE_BODY_SHOULD_NOT_APPEAR_IN_OVERVIEW");
        await Login(t, t.Admin); var response = await t.Client.GetAsync("/portal/admin/daily-notes");
        Assert.True(response.Headers.CacheControl?.NoStore); var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("PRIVATE_NOTE_BODY", text); Assert.DoesNotContain("passwordHash", text); Assert.DoesNotContain(t.Teacher.Email!, text);
        var tomorrow = PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()).AddDays(1);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.GetAsync($"/portal/admin/daily-notes?date={tomorrow:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.GetAsync("/portal/admin/daily-notes?date=no")).StatusCode);
    }

    [PortalPostgresTheory]
    [InlineData("2026-10-19T13:59:59Z", "2026-10-19T14:00:00Z")]
    [InlineData("2026-10-19T14:00:00Z", "2026-10-19T14:00:00Z")]
    [InlineData("2026-10-19T17:25:00Z", "2026-10-19T17:25:00Z")]
    [InlineData("2026-12-31T22:01:00Z", "2027-01-01T14:00:00Z")]
    public async Task DatabaseReleaseCalculationUsesSubmissionDayAndSouthAfricanTime(string submitted, string expected)
    {
        await using var db = await PortalPostgresFixture.Create();
        Assert.Equal(DateTimeOffset.Parse(expected).UtcDateTime, await db.Scalar<DateTime>(
            "SELECT public.portal_note_release_at(@submitted)", ("submitted", DateTimeOffset.Parse(submitted))));
    }
}
