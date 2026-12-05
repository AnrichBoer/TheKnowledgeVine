using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KnowledgeVineAPI.Services.Mail;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace KnowledgeVineAPI.Tests;

public class PortalNotificationTransportTests
{
    private sealed class Environment:IHostEnvironment{public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="Test";public string ContentRootPath{get;set;}="/tmp";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}
    private sealed class Mail:IEmailTransport{public bool IsAvailable=>true;public List<EmailContent> Messages {get;}=[];public Task SendAsync(EmailContent content,CancellationToken ct){Messages.Add(content);return Task.CompletedTask;}}
    private sealed class Network:HttpMessageHandler,IHttpClientFactory{
        public int Calls;public string Encoding="";public byte[] Payload=[];public HttpStatusCode Status=HttpStatusCode.Created;
        public HttpClient CreateClient(string name)=>new(this,false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){Calls++;Encoding=string.Join(',',request.Content!.Headers.ContentEncoding);Payload=await request.Content.ReadAsByteArrayAsync(ct);Assert.Equal("vapid",request.Headers.Authorization!.Scheme);return new(Status);}
    }
    [Fact]
    public async Task PreviewCannotContactEmailOrPushAndLivePushUsesModernEncryptedEncoding(){
        var directory=Path.Combine(Path.GetTempPath(),"knowledgevine-push-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);var file=Path.Combine(directory,"keys.json");
        try {
            using var ec=ECDsa.Create(ECCurve.NamedCurves.nistP256);var key=ec.ExportParameters(true);var pub=WebEncoders.Base64UrlEncode([4,..key.Q.X!,..key.Q.Y!]);
            File.WriteAllText(file,JsonSerializer.Serialize(new{publicKey=pub,privateKey=WebEncoders.Base64UrlEncode(key.D!)}));if(!OperatingSystem.IsWindows())File.SetUnixFileMode(file,UnixFileMode.UserRead|UnixFileMode.UserWrite);
            var values=new Dictionary<string,string?>{{"Portal:Notifications:Mode","Preview"},{"Portal:Notifications:KeyFile",file},{"Portal:Notifications:SendingEnabled","true"},{"Portal:Notifications:AllowedRecipients:0","test@example.test"},{"Portal:PublicUrl","https://school.example.test"}};
            var network=new Network();var mail=new Mail();var options=new PortalNotificationOptions(new ConfigurationBuilder().AddInMemoryCollection(values).Build(),new Environment());
            var transport=new PortalNotificationTransport(options,mail,network,TimeProvider.System);
            using var recipient=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);var q=recipient.ExportParameters(false);var subscription=new PushRegistration("https://fcm.googleapis.com/fcm/send/fictional",new(WebEncoders.Base64UrlEncode([4,..q.Q.X!,..q.Q.Y!]),WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16))));
            Assert.Equal("preview",(await transport.Push(subscription,"test@example.test",Guid.NewGuid(),DateTime.UtcNow.AddHours(1),default)).State);Assert.Equal("preview",(await transport.Email("test@example.test",Guid.NewGuid(),default)).State);Assert.Equal(0,network.Calls);Assert.Empty(mail.Messages);
            values["Portal:Notifications:Mode"]="Live";options=new(new ConfigurationBuilder().AddInMemoryCollection(values).Build(),new Environment());transport=new(options,mail,network,TimeProvider.System);
            Assert.Equal("sent",(await transport.Push(subscription,"test@example.test",Guid.NewGuid(),DateTime.UtcNow.AddHours(1),default)).State);Assert.Equal("aes128gcm",network.Encoding);Assert.DoesNotContain(PortalNotificationTransport.Message,Encoding.UTF8.GetString(network.Payload));
            Assert.Equal("suppressed",(await transport.Email("unapproved@example.test",Guid.NewGuid(),default)).State);Assert.Empty(mail.Messages);
            Assert.Equal("sent",(await transport.Email("test@example.test",Guid.NewGuid(),default)).State);Assert.Contains("https://school.example.test/portal/parent",Assert.Single(mail.Messages).TextBody);Assert.NotNull(mail.Messages[0].MessageId);
            network.Status=HttpStatusCode.Gone;Assert.Equal("gone",(await transport.Push(subscription,"test@example.test",Guid.NewGuid(),DateTime.UtcNow.AddHours(1),default)).State);
        }finally{Directory.Delete(directory,true);}
    }
}
