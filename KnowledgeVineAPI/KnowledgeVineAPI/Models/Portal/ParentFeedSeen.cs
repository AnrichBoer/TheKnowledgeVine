namespace KnowledgeVineAPI.Models.Portal;

public sealed class ParentFeedSeen
{
    public Guid ParentUserId { get; set; }
    public Guid StudentId { get; set; }
    public DateTime LastSeenAt { get; set; }
}
