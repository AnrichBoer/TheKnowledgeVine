namespace KnowledgeVineAPI.Models.Portal;

public sealed class DailyUpdate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public DateOnly UpdateDate { get; set; }
    public string NoteText { get; set; } = string.Empty;
    public string[] PottyChecks { get; set; } = [];
    public int? ChangesVisits { get; set; }
    public string PottyNotes { get; set; } = "";
    public string? Breakfast { get; set; }
    public string? Snack { get; set; }
    public string? Lunch { get; set; }
    public string[] Moods { get; set; } = [];
    public string MoodOther { get; set; } = "";
    public string? NapStatus { get; set; }
    public string? NapStart { get; set; }
    public string? NapEnd { get; set; }
    public string Status { get; set; } = DailyUpdateStatuses.Draft;
    public Guid CreatedByUserId { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? SharedAt { get; set; }
    public DateTime? ReleaseAt { get; set; }
    public int Version { get; set; }
    public int PublicationEpoch { get; set; }
}

public static class DailyUpdateStatuses
{
    public const string Draft = "draft";
    public const string Shared = "shared";
}
