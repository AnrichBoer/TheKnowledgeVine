using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Controllers;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.WebUtilities;

namespace KnowledgeVineAPI.Tests;

public class PortalAgreementTests
{
    private static PortalAgreementInput Accepted => new(true, PortalLegalDocuments.TermsId, PortalLegalDocuments.PrivacyId);

    [Fact]
    public void PublishedNoticeHasConfirmedDetailsNoPlaceholdersAndStableHash()
    {
        var doc=PortalLegalDocuments.Privacy;
        Assert.Contains("Anrich Boer",doc.Markdown); Assert.Contains("anrich@knowledgevinemontessori.co.za",doc.Markdown);
        Assert.Contains("Afrihost in South Africa",doc.Markdown); Assert.Contains("Google Fonts",doc.Markdown);
        Assert.DoesNotContain("[",doc.Markdown); Assert.DoesNotContain("[",PortalLegalDocuments.Terms.Markdown);
        Assert.Equal(64,doc.Sha256.Length);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(doc.Markdown))),doc.Sha256);
    }

    [PortalBootstrapFact]
    public async Task DocumentsAreReadableWithoutAnAccountAndHaveNoStoreHeaders()
    {
        await using var t=await PortalAuthHttpTests.AuthFixture.Create();
        foreach(var id in new[]{"terms","privacy",PortalLegalDocuments.TermsId,PortalLegalDocuments.PrivacyId})
        {
            var response=await t.Client.GetAsync("/portal/legal/"+id);
            Assert.Equal(HttpStatusCode.OK,response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.NotEmpty((await response.Content.ReadFromJsonAsync<PortalLegalDocument>())!.Markdown);
        }
        Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync("/portal/legal/unrecognised")).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task ContextRequiresAValidTokenAndIdentifiesParentSetupWithoutConsumingTheInvitation()
    {
        await using var t=await PortalAuthHttpTests.AuthFixture.Create();
        await t.Recover(t.Pending.Email!); var request=Request(t.Factory.Mail.Messages.Last());
        await t.Csrf();
        var teacher=await t.Client.PostAsJsonAsync("/portal/auth/setup-context",request);
        Assert.False((await teacher.Content.ReadFromJsonAsync<PortalSetupContext>())!.RequiresParentAgreement);
        await t.ChangeUser(t.Pending.Id,async(users,user)=>Assert.True((await users.AddToRoleAsync(user,PortalRoles.Parent)).Succeeded));
        var parent=await t.Client.PostAsJsonAsync("/portal/auth/setup-context",request);
        Assert.True((await parent.Content.ReadFromJsonAsync<PortalSetupContext>())!.RequiresParentAgreement);
        Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync("/portal/auth/setup-context",new {request.UserId,token="invalid"})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await t.Complete(t.Factory.Mail.Messages.Last(),true)).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task MissingUncheckedAndOutdatedAcceptanceCannotActivateAParentOrConsumeTheirLink()
    {
        await using var t=await PendingParent(); var message=t.Factory.Mail.Messages.Last(); var request=Request(message);
        foreach(var agreement in new PortalAgreementInput?[]{null,new(false,Accepted.TermsVersion,Accepted.PrivacyVersion),new(true,"old-terms",Accepted.PrivacyVersion),new(true,Accepted.TermsVersion,"old-privacy")})
        {
            await t.Csrf(); var response=await t.Client.PostAsJsonAsync("/portal/auth/setup-password",new {request.UserId,request.Token,password="Fictional-Changed-Password-73!",agreement});
            Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
            await using var scope=t.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            var user=await db.Users.AsNoTracking().SingleAsync(u=>u.Id==t.Pending.Id);
            Assert.Null(user.PasswordHash); Assert.False(user.EmailConfirmed); Assert.Empty(await db.PortalAgreements.ToListAsync());
        }
        Assert.Equal(HttpStatusCode.OK,(await t.Complete(message,true)).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task SuccessfulSetupAtomicallyRecordsTheExactDocumentsOnceAndResetDoesNotRequireAgreement()
    {
        await using var t=await PendingParent(); var message=t.Factory.Mail.Messages.Last();
        Assert.Equal(HttpStatusCode.OK,(await t.Complete(message,true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await t.Complete(message,true)).StatusCode);
        await using(var scope=t.Factory.Services.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>(); var row=await db.PortalAgreements.SingleAsync();
            Assert.Equal(t.Pending.Id,row.UserId); Assert.Equal(PortalLegalDocuments.TermsId,row.TermsVersion);
            Assert.Equal(PortalLegalDocuments.Privacy.Markdown,row.PrivacyText); Assert.Equal(PortalLegalDocuments.Terms.Markdown,row.TermsText);
            Assert.Equal(PortalLegalDocuments.Privacy.Sha256,row.PrivacySha256); Assert.Equal(PortalLegalDocuments.Terms.Sha256,row.TermsSha256);
            Assert.InRange(row.AcceptedAt,DateTime.UtcNow.AddMinutes(-2),DateTime.UtcNow.AddMinutes(2));
        }
        await t.Recover(t.Pending.Email!);
        var reset=Request(t.Factory.Mail.Messages.Last()); await t.Csrf();
        Assert.Equal(HttpStatusCode.OK,(await t.Client.PostAsJsonAsync("/portal/auth/reset-password",new {reset.UserId,reset.Token,password="Fictional-Another-Password-81!"})).StatusCode);
        await using var final=t.Factory.Services.CreateAsyncScope(); Assert.Single(await final.ServiceProvider.GetRequiredService<PortalDbContext>().PortalAgreements.ToListAsync());
    }

    [PortalBootstrapFact]
    public async Task WeakPasswordCannotLeaveAcceptanceEvidenceOrAConfirmedAccount()
    {
        await using var t=await PendingParent(); var request=Request(t.Factory.Mail.Messages.Last()); await t.Csrf();
        Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync("/portal/auth/setup-password",new {request.UserId,request.Token,password="weakpasswordwithoutdigits",agreement=Accepted})).StatusCode);
        await using(var scope=t.Factory.Services.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>(); Assert.Empty(await db.PortalAgreements.ToListAsync());
            var user=await db.Users.SingleAsync(u=>u.Id==t.Pending.Id); Assert.Null(user.PasswordHash); Assert.False(user.EmailConfirmed);
        }
        Assert.Equal(HttpStatusCode.OK,(await t.Complete(t.Factory.Mail.Messages.Last(),true)).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task EvidenceFailureRollsBackPasswordAndKeepsTheInvitationUsable()
    {
        await using var t=await PendingParent(); var request=Request(t.Factory.Mail.Messages.Last());
        await using(var scope=t.Factory.Services.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            await db.Database.ExecuteSqlRawAsync("""
                CREATE FUNCTION pg_temp.reject_agreement() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Test-only evidence failure'; END $$;
                CREATE TRIGGER reject_evidence BEFORE INSERT ON pg_temp.portal_agreements FOR EACH ROW EXECUTE FUNCTION pg_temp.reject_agreement();
                """);
            await Assert.ThrowsAsync<DbUpdateException>(()=>scope.ServiceProvider.GetRequiredService<PortalAccountLinks>().SetPasswordAsync(request.UserId,request.Token,"Fictional-Changed-Password-73!",true,default,Accepted));
            db.ChangeTracker.Clear(); var user=await db.Users.SingleAsync(u=>u.Id==t.Pending.Id);
            Assert.Null(user.PasswordHash); Assert.False(user.EmailConfirmed); Assert.Empty(await db.PortalAgreements.ToListAsync());
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_evidence ON pg_temp.portal_agreements");
        }
        Assert.Equal(HttpStatusCode.OK,(await t.Complete(t.Factory.Mail.Messages.Last(),true)).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task EvidenceCannotBeRewrittenOrDeletedByNormalDatabaseOperations()
    {
        await using var t=await PendingParent(); Assert.Equal(HttpStatusCode.OK,(await t.Complete(t.Factory.Mail.Messages.Last(),true)).StatusCode);
        await using var scope=t.Factory.Services.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER protect_evidence BEFORE UPDATE OR DELETE ON pg_temp.portal_agreements FOR EACH ROW EXECUTE FUNCTION public.portal_protect_agreement()");
        await Assert.ThrowsAsync<Npgsql.PostgresException>(()=>db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.portal_agreements SET terms_text='altered'"));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(()=>db.Database.ExecuteSqlRawAsync("DELETE FROM pg_temp.portal_agreements"));
        Assert.Equal(PortalLegalDocuments.Terms.Markdown,(await db.PortalAgreements.SingleAsync()).TermsText);
    }

    private static PortalSetupContextRequest Request(PortalAccountMessage message)
    {
        var values=QueryHelpers.ParseQuery(message.Link.Fragment[1..]);
        return new(Guid.Parse(values["userId"].ToString()),values["token"].ToString());
    }
    private static async Task<PortalAuthHttpTests.AuthFixture> PendingParent()
    {
        var t=await PortalAuthHttpTests.AuthFixture.Create();
        await t.ChangeUser(t.Pending.Id,async(users,user)=>Assert.True((await users.AddToRoleAsync(user,PortalRoles.Parent)).Succeeded));
        await t.Recover(t.Pending.Email!); return t;
    }
}
