using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public class PortalStudentPhotoPermissionTests
{
    private const string Url = "/portal/admin/students";
    private static SaveStudentRequest Input(PhotoPermissionRequest? permission = null) =>
        new("Fictional", "Photo learner", null, true, [], null, [], InitialPhotoPermission: permission);
    private static PhotoPermissionRequest Permission(bool family = true, bool group = false) =>
        new(family, group, "  Signed fictional school permission form.  ", 0, true);

    private static async Task SignIn(AuthFixture t)
    { Assert.Equal(HttpStatusCode.OK, (await t.Login(t.Admin)).StatusCode); await t.Csrf(); }

    [PortalBootstrapFact]
    public async Task StudentCreationWithoutPermissionKeepsBothAudiencesBlocked()
    {
        await using var t = await AuthFixture.Create(); await SignIn(t);
        var response = await t.Client.PostAsJsonAsync(Url, Input());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var child = (await response.Content.ReadFromJsonAsync<AdminStudent>())!;
        var window = (await t.Client.GetFromJsonAsync<PhotoWindow>("/portal/photos/admin"))!;
        var photoChild = Assert.Single(window.Children, c => c.Id == child.Id);
        Assert.False(photoChild.FamilyAllowed); Assert.False(photoChild.GroupAllowed); Assert.Equal(0, photoChild.PermissionVersion);
        await using var scope = t.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        Assert.Empty(await db.PhotoPermissions.ToArrayAsync()); Assert.Empty(await db.PhotoEvents.ToArrayAsync());
    }

    [PortalBootstrapFact]
    public async Task InitialPermissionPreservesAudienceChoicesLinksAndExistingPermissionAudit()
    {
        await using var t = await AuthFixture.Create(); await SignIn(t);
        foreach (var (family, group) in new[] { (true, false), (false, true), (true, true) })
        {
            var request = Input(Permission(family, group)) with { TeacherUserIds = [t.Teacher.Id], ParentIds = [t.Parent.Id] };
            var response = await t.Client.PostAsJsonAsync(Url, request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var child = (await response.Content.ReadFromJsonAsync<AdminStudent>())!;
            Assert.Contains(t.Teacher.Id, child.TeacherUserIds); Assert.Contains(t.Parent.Id, child.ParentIds);
            await using var scope = t.Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            var permission = await db.PhotoPermissions.SingleAsync(p => p.StudentId == child.Id);
            Assert.Equal(family, permission.FamilyAllowed); Assert.Equal(group, permission.GroupAllowed);
            Assert.Equal("Signed fictional school permission form.", permission.Evidence);
            Assert.Equal(t.Admin.Id, permission.RecordedByUserId); Assert.Equal(1, permission.Version);
            Assert.NotEqual(default, permission.RecordedAt);
            var audit = await db.PhotoEvents.SingleAsync(e => e.StudentId == child.Id);
            Assert.Equal("permission", audit.Kind); Assert.Equal(t.Admin.Id, audit.ActorId);
            using var json = JsonDocument.Parse(audit.ContentJson);
            Assert.Equal(family, json.RootElement.GetProperty("FamilyAllowed").GetBoolean());
            Assert.Equal(group, json.RootElement.GetProperty("GroupAllowed").GetBoolean());
        }
        Assert.Empty(t.Factory.Mail.Messages);
    }

    [PortalBootstrapFact]
    public async Task InvalidInitialPermissionRollsBackStudentAndAllAccessLinks()
    {
        await using var t = await AuthFixture.Create(); await SignIn(t);
        var invalid = new[] {
            Permission() with { Verified = false }, Permission() with { Evidence = "   " },
            Permission() with { Evidence = new string('x', 501) }, Permission() with { ExpectedVersion = 1 }
        };
        foreach (var permission in invalid)
        {
            var request = Input(permission) with { TeacherUserIds = [t.Teacher.Id], ParentIds = [t.Parent.Id] };
            Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PostAsJsonAsync(Url, request)).StatusCode);
        }
        await using var scope = t.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        Assert.Empty(await db.Students.AsNoTracking().ToArrayAsync());
        Assert.Empty(await db.StudentTeachers.ToArrayAsync()); Assert.Empty(await db.ParentStudents.ToArrayAsync());
        Assert.Empty(await db.PhotoPermissions.ToArrayAsync()); Assert.Empty(await db.PhotoEvents.ToArrayAsync());
    }

    [PortalBootstrapFact]
    public async Task EditingAccessCannotReplaceOrResetPhotoPermission()
    {
        await using var t = await AuthFixture.Create(); await SignIn(t);
        var response = await t.Client.PostAsJsonAsync(Url, Input(Permission()));
        var child = (await response.Content.ReadFromJsonAsync<AdminStudent>())!;
        var edit = Input() with { ExpectedUpdatedAt = child.UpdatedAt, ExpectedParentIds = child.ParentIds, TeacherUserIds = [] };
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PutAsJsonAsync(Url + "/" + child.Id,
            edit with { InitialPhotoPermission = Permission(false, true) })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await t.Client.PutAsJsonAsync(Url + "/" + child.Id, edit)).StatusCode);
        await using var scope = t.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var saved = await db.PhotoPermissions.SingleAsync(p => p.StudentId == child.Id);
        Assert.True(saved.FamilyAllowed); Assert.False(saved.GroupAllowed); Assert.Equal(1, saved.Version);
        Assert.Single(await db.PhotoEvents.ToArrayAsync());
    }

    [PortalBootstrapFact]
    public async Task InitialPermissionUsesAdminRoleAndAntiforgeryBoundaries()
    {
        await using var t = await AuthFixture.Create();
        Assert.Equal(HttpStatusCode.Unauthorized, (await t.Client.PostAsJsonAsync(Url, Input(Permission()))).StatusCode);
        foreach (var user in new[] { t.Teacher, t.Parent })
        {
            await t.Login(user); await t.Csrf();
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Client.PostAsJsonAsync(Url, Input(Permission()))).StatusCode);
            await t.SignOut();
        }
        await SignIn(t); t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Client.PostAsJsonAsync(Url, Input(Permission()))).StatusCode);
    }
}
