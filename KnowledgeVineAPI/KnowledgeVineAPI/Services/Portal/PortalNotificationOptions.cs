using System.Security.Cryptography;
using System.Text.Json;

namespace KnowledgeVineAPI.Services.Portal;

public sealed class PortalNotificationOptions
{
    public string Mode {get;}
    public bool Preview=>Mode=="Preview";
    public bool Enabled=>Mode is "Preview" or "Live";
    public bool Generate {get;}
    public bool Send {get;}
    public bool Worker {get;}
    public DateTime? ActivatedAt {get;}
    public string PublicKey {get;}="";
    internal string PrivateKey {get;}="";
    public string KeyId {get;}="";
    public string Subject {get;}
    public Uri PortalUrl {get;}
    public string[] TestRecipients {get;}
    public bool RestrictRecipients {get;}
    public bool PushConfigured=>PublicKey.Length>0&&PrivateKey.Length>0;
    public PortalNotificationOptions(IConfiguration config,IHostEnvironment environment)
    {
        Mode=config["Portal:Notifications:Mode"]??"Off";
        if(Mode is not("Off" or "Preview" or "Live"))throw new InvalidOperationException("Choose a valid notification mode.");
        Generate=config.GetValue("Portal:Notifications:GenerationEnabled",false);Send=config.GetValue("Portal:Notifications:SendingEnabled",false);
        Worker=config.GetValue("Portal:Notifications:WorkerEnabled",false);
        if(DateTimeOffset.TryParse(config["Portal:Notifications:ActivatedAt"],out var activation))ActivatedAt=activation.UtcDateTime;
        PortalUrl=new Uri((config["Portal:PublicUrl"]??"http://localhost:4200").TrimEnd('/')+"/portal/parent");
        if(Mode=="Live"&&(!PortalUrl.IsAbsoluteUri||PortalUrl.Scheme!="https"))throw new InvalidOperationException("Live notification links require HTTPS.");
        Subject=config["Portal:Notifications:Subject"]??"mailto:info@knowledgevinemontessori.co.za";
        if(!Uri.TryCreate(Subject,UriKind.Absolute,out var subject)||subject.Scheme is not("mailto" or "https"))throw new InvalidOperationException("Configure a valid notification contact.");
        RestrictRecipients=environment.IsDevelopment()||config.GetValue("Portal:Notifications:RestrictRecipients",false);
        TestRecipients=config.GetSection("Portal:Notifications:AllowedRecipients").Get<string[]>()??[];
        var keyFile=config["Portal:Notifications:KeyFile"];
        if(!string.IsNullOrWhiteSpace(keyFile)&&File.Exists(keyFile)) {
            if(!OperatingSystem.IsWindows()&&(File.GetUnixFileMode(keyFile)&(UnixFileMode.GroupRead|UnixFileMode.GroupWrite|UnixFileMode.OtherRead|UnixFileMode.OtherWrite))!=0)
                throw new InvalidOperationException("Notification signing keys must be owner-only.");
            var keys=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(keyFile))??throw new InvalidOperationException("Invalid notification keys.");
            PublicKey=keys["publicKey"];PrivateKey=keys["privateKey"];
            var pub=PortalPushValidation.Decode(PublicKey);var priv=PortalPushValidation.Decode(PrivateKey);
            if(pub.Length!=65||pub[0]!=4||priv.Length!=32)throw new InvalidOperationException("Invalid notification signing keys.");
            var point=new ECPoint{X=pub[1..33],Y=pub[33..65]};
            using var key=ECDsa.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,D=priv,Q=point});
            using var verifier=ECDsa.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=point});
            var check="KnowledgeVine notification key check"u8.ToArray();
            if(!verifier.VerifyData(check,key.SignData(check,HashAlgorithmName.SHA256),HashAlgorithmName.SHA256))throw new InvalidOperationException("Notification key pair does not match.");
            KeyId=Convert.ToHexStringLower(SHA256.HashData(pub));
        }
    }
}
