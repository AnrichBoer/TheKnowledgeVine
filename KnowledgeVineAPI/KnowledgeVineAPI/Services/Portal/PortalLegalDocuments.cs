using System.Security.Cryptography;
using System.Text;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record PortalLegalDocument(string Id, string Title, string Version, string EffectiveDate, string Sha256, string Markdown);
public sealed record PortalAgreementInput(bool Accepted, string? TermsVersion, string? PrivacyVersion);
public sealed record PortalSetupContext(bool RequiresParentAgreement, string TermsVersion, string PrivacyVersion);

public static class PortalLegalDocuments
{
    // Published resources are versioned. Future revisions get new files/IDs; existing evidence
    // also keeps the exact document text, independent of the running application release.
    public const string TermsId = "parent-terms-2026-10-21-v1";
    public const string PrivacyId = "privacy-2026-11-23-v1";
    public static PortalLegalDocument Terms { get; } = Read(TermsId, "Parent Portal Terms of Use");
    public static PortalLegalDocument Privacy { get; } = Read(PrivacyId, "Privacy Notice");

    public static PortalLegalDocument? Find(string id) => id switch
    {
        TermsId or "terms" => Terms,
        PrivacyId or "privacy" => Privacy,
        "privacy-2026-10-27-v1" => Read("privacy-2026-10-27-v1", "Privacy Notice"),
        "privacy-2026-10-22-v1" => Read("privacy-2026-10-22-v1", "Privacy Notice"),
        "privacy-2026-10-21-v1" => Read("privacy-2026-10-21-v1", "Privacy Notice"),
        _ => null
    };

    private static PortalLegalDocument Read(string id, string title)
    {
        var assembly = typeof(PortalLegalDocuments).Assembly;
        using var stream = assembly.GetManifestResourceStream($"KnowledgeVineAPI.Legal.{id}.md")
            ?? throw new InvalidOperationException("The portal legal document is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd().Replace("\r\n", "\n");
        var date = System.Text.RegularExpressions.Regex.Match(id, @"\d{4}-\d{2}-\d{2}").Value;
        return new(id, title, date+"-v1", date, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))), text);
    }
}
