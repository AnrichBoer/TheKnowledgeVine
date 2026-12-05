namespace KnowledgeVineAPI.Models.Portal;

public sealed class WeeklyReminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly WeekStart { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTime PostedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? RemovedAt { get; set; }
    public int Version { get; set; }
}
