namespace KnowledgeVineAPI.Models.Portal;

public sealed class PortalProfileChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorUserId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? StudentId { get; set; }
    public string BeforeFirstName { get; set; } = "";
    public string BeforeLastName { get; set; } = "";
    public string AfterFirstName { get; set; } = "";
    public string AfterLastName { get; set; } = "";
    public DateTime ChangedAt { get; set; }
}
