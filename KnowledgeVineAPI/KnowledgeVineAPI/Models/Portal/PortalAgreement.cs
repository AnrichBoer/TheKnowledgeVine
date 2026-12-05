namespace KnowledgeVineAPI.Models.Portal;

// Evidence of terms acceptance and notice acknowledgement, not child-data processing consent.
public sealed class PortalAgreement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string TermsVersion { get; set; } = "";
    public string TermsSha256 { get; set; } = "";
    public string TermsText { get; set; } = "";
    public string PrivacyVersion { get; set; } = "";
    public string PrivacySha256 { get; set; } = "";
    public string PrivacyText { get; set; } = "";
    public DateTime AcceptedAt { get; set; }
}
