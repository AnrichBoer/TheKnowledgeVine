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

public class PortalDailyCareTests
{
    private static string Editor(Guid id) => $"/portal/teacher/students/{id}/note";
    private static string Feed(Guid id) => $"/portal/parent/children/{id}/updates";
    private static DailyCareDetails Example() => new()
    {
        Potty = ["dry", "wet", "bm", "toilet"], ChangesVisits = 3, PottyNotes = "Used the potty after lunch.",
        Breakfast = "all", Snack = "some", Lunch = "little_none", Moods = ["happy", "calm", "other"],
        MoodOther = "Excited about the garden.", Nap = "slept", NapStart = "12:15", NapEnd = "13:20"
    };
    private static void Same(DailyCareDetails expected, DailyCareDetails? actual)
        => Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
    private static async Task Login(AuthFixture t, PortalUser user, string password = "Fictional-Portal-Password-42!")
    { Assert.Equal(HttpStatusCode.OK, (await t.Login(user, password)).StatusCode); await t.Csrf(); }
    private static async Task<AdminStudent> Child(AuthFixture t)
    {
        await Login(t, t.Admin);
        var r = await t.Client.PostAsJsonAsync("/portal/admin/students", new SaveStudentRequest(
            "Care", "Fictional", null, true, [t.Parent.Id], null, [], [t.Teacher.Id]));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode); return (await r.Content.ReadFromJsonAsync<AdminStudent>())!;
    }
    private static SaveTeacherNoteRequest Input(AuthFixture t, DailyCareDetails? care, bool share = false, int? version = null, string text = "")
        => new(PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()), text, share, version, care);
    private static async Task<TeacherNote> Save(AuthFixture t, Guid id, SaveTeacherNoteRequest input)
    {
        var r = await t.Client.PutAsJsonAsync(Editor(id), input);
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<TeacherEditor>())!.Note!;
    }

    [PortalBootstrapFact]
    public async Task AllPaperDetailsAndNotesSurviveHostRestartAndStayPrivateUntilRelease()
    {
        await using var t = await AuthFixture.Create(); var now = t.Factory.Clock.GetUtcNow();
        t.Factory.Clock.Set(new(now.Year, now.Month, now.Day, 13, 30, 0, TimeSpan.Zero));
        var child = await Child(t); await Login(t, t.Teacher);
        var draft = await Save(t, child.Id, Input(t, Example(), text: "A lovely discovery in the garden."));
        Same(Example(), draft.Care); Assert.Null(draft.ReleaseAt);
        await t.RestartApi(); await Login(t, t.Teacher);
        Same(Example(), (await t.Client.GetFromJsonAsync<TeacherEditor>(Editor(child.Id)))!.Note!.Care);
        var shared = await Save(t, child.Id, Input(t, Example(), true, draft.Version, draft.NoteText));
        Assert.False(shared.IsReleased); await Login(t, t.Parent);
        Assert.Empty((await t.Client.GetFromJsonAsync<ParentFeed>(Feed(child.Id)))!.Notes);
        Assert.Equal(HttpStatusCode.NotFound, (await t.Client.GetAsync(Feed(child.Id)+"/"+shared.Id)).StatusCode);
        await t.ApproveNote(shared.Id);
        t.Factory.Clock.Advance(TimeSpan.FromMinutes(30)); await Login(t, t.Parent);
        var response = await t.Client.GetAsync(Feed(child.Id)); Assert.True(response.Headers.CacheControl?.NoStore);
        var visible = Assert.Single((await response.Content.ReadFromJsonAsync<ParentFeed>())!.Notes);
        Same(Example(), visible.Care); Assert.Equal(draft.NoteText, visible.NoteText);
        Same(Example(), (await t.Client.GetFromJsonAsync<ParentNote>(Feed(child.Id)+"/"+shared.Id))!.Care);
        Assert.Empty(t.Factory.Mail.Messages);
    }

    [PortalBootstrapFact]
    public async Task ChecklistOnlyIsValidAndOldTextOnlyClientsDoNotEraseSavedCare()
    {
        await using var t = await AuthFixture.Create(); var child = await Child(t); await Login(t, t.Teacher);
        var first = await Save(t, child.Id, Input(t, new() { Breakfast = "all", ChangesVisits = 0 }, true));
        Assert.Equal("", first.NoteText); Assert.Equal("shared", first.Status);
        var oldClient = await Save(t, child.Id, Input(t, null, true, first.Version, "A short additional note."));
        Assert.Equal("all", oldClient.Care!.Breakfast); Assert.Equal(0, oldClient.Care.ChangesVisits);
        Assert.Equal(first.ReleaseAt, oldClient.ReleaseAt);
        var empty = await t.Client.PutAsJsonAsync(Editor(child.Id), Input(t, new(), true, oldClient.Version));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(oldClient.Version, (await t.Client.GetFromJsonAsync<TeacherEditor>(Editor(child.Id)))!.Note!.Version);
    }

    [PortalBootstrapTheory]
    [InlineData("potty")]
    [InlineData("duplicate-mood")]
    [InlineData("null-moods")]
    [InlineData("changes")]
    [InlineData("food")]
    [InlineData("notes-length")]
    [InlineData("other-without-check")]
    [InlineData("nap-status")]
    [InlineData("nap-format")]
    [InlineData("nap-order")]
    public async Task InvalidCareIsRejectedWithoutPersistingAnyPartOfTheUpdate(string invalid)
    {
        await using var t = await AuthFixture.Create(); var child = await Child(t); await Login(t, t.Teacher);
        var care = invalid switch
        {
            "potty" => new DailyCareDetails { Potty = ["invented"] },
            "duplicate-mood" => new() { Moods = ["happy", "happy"] },
            "null-moods" => new() { Moods = null! },
            "changes" => new() { ChangesVisits = -1 },
            "food" => new() { Breakfast = "all,some" },
            "notes-length" => new() { PottyNotes = new string('a', 301) },
            "other-without-check" => new() { MoodOther = "Unselected hidden information" },
            "nap-status" => new() { Nap = "no_nap", NapStart = "12:00" },
            "nap-format" => new() { Nap = "slept", NapStart = "25:00", NapEnd = "26:00" },
            _ => new() { Nap = "slept", NapStart = "13:30", NapEnd = "12:30" }
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(Editor(child.Id), Input(t, care, text: "Valid text"))).StatusCode);
        Assert.Null((await t.Client.GetFromJsonAsync<TeacherEditor>(Editor(child.Id)))!.Note);
    }

    [PortalBootstrapFact]
    public async Task PartialNapTimesCanBeDraftedButMustBeCompletedOrClearedBeforeSharing()
    {
        await using var t = await AuthFixture.Create(); var child = await Child(t); await Login(t, t.Teacher);
        var care = new DailyCareDetails { Nap = "slept", NapStart = "12:00" };
        var draft = await Save(t, child.Id, Input(t, care));
        Assert.Equal("12:00", draft.Care!.NapStart);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(Editor(child.Id), Input(t, care, true, draft.Version))).StatusCode);
        var shared = await Save(t, child.Id, Input(t, new() { Nap = "no_nap" }, true, draft.Version));
        Assert.Equal("no_nap", shared.Care!.Nap); Assert.Null(shared.Care.NapStart); Assert.Null(shared.Care.NapEnd);
    }

    [PortalBootstrapFact]
    public async Task AnotherAssignedTeacherCorrectsCareWithoutOverwritingAStaleVersionOrChangingRelease()
    {
        await using var t = await AuthFixture.Create(); var child = await Child(t);
        await t.ChangeUser(t.Pending.Id, async (users, u) => {
            Assert.True((await users.AddPasswordAsync(u, "Fictional-Second-Teacher-42!")).Succeeded);
            u.EmailConfirmed = true; Assert.True((await users.UpdateAsync(u)).Succeeded);
        });
        var r = await t.Client.PutAsJsonAsync("/portal/admin/students/"+child.Id, new SaveStudentRequest(
            child.FirstName, child.LastName, null, true, child.ParentIds, child.UpdatedAt, child.ParentIds, [t.Teacher.Id,t.Pending.Id]));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        await Login(t, t.Teacher); var first = await Save(t, child.Id, Input(t, Example(), true));
        await Login(t, t.Pending, "Fictional-Second-Teacher-42!");
        var correction = Example() with { Lunch = "all", Moods = ["calm"], MoodOther = "" };
        var latest = await Save(t, child.Id, Input(t, correction, true, first.Version));
        Assert.Equal(first.AuthorName, latest.AuthorName); Assert.Equal(first.ReleaseAt, latest.ReleaseAt); Assert.Equal(first.SharedAt, latest.SharedAt);
        await Login(t, t.Teacher);
        Assert.Equal(HttpStatusCode.Conflict, (await t.Client.PutAsJsonAsync(Editor(child.Id), Input(t, Example(), true, first.Version))).StatusCode);
        Same(correction, (await t.Client.GetFromJsonAsync<TeacherEditor>(Editor(child.Id)))!.Note!.Care);
    }

    [PortalPostgresFact]
    public async Task DatabaseChecksRejectInvalidObservationsAndSupportChecklistOnlySharing()
    {
        await using var t = await PortalPostgresFixture.Create();
        await t.ExpectFailure("23514", () => t.Execute("""
            INSERT INTO daily_updates(id,student_id,update_date,note_text,status,created_by_user_id,updated_by_user_id,potty_checks)
            VALUES(gen_random_uuid(),@child,@day,'A valid note','draft',@teacher,@teacher,ARRAY['invalid']);
            """, ("child",t.Child.Id),("day",t.SchoolDate),("teacher",t.Teacher.Id)));
        await t.Execute("""
            INSERT INTO daily_updates(id,student_id,update_date,note_text,status,created_by_user_id,updated_by_user_id,breakfast)
            VALUES(gen_random_uuid(),@child,@day,'','shared',@teacher,@teacher,'all');
            """, ("child",t.Child.Id),("day",t.SchoolDate),("teacher",t.Teacher.Id));
        Assert.Equal("all", await t.Scalar<string>("SELECT breakfast FROM daily_updates WHERE student_id=@child",("child",t.Child.Id)));
        await t.ExpectFailure("23514", () => t.Execute("UPDATE daily_updates SET nap_status='no_nap',nap_start='12:00' WHERE student_id=@child",("child",t.Child.Id)));
    }
}
