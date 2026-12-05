namespace KnowledgeVineAPI.Models.Portal;

public sealed class ParentMessage
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid ParentUserId { get; set; }
    public string Message { get; set; } = "";
    public DateOnly TargetDate { get; set; }
    public DateTime SentAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int Version { get; set; } = 1;
}
