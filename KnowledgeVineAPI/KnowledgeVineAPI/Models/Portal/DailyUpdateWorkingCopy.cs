using System.Text.Json;

namespace KnowledgeVineAPI.Models.Portal;

// One shared generation per child/date. Consumed rows retain only retry/version metadata.
public sealed class DailyUpdateWorkingCopy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public DateOnly UpdateDate { get; set; }
    public string State { get; set; } = "active";
    public string NoteText { get; set; } = "";
    public string CareJson { get; set; } = "{}";
    public int? BaseNoteVersion { get; set; }
    public int Version { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid LastRequestId { get; set; }
    public string LastRequestHash { get; set; } = "";
    public int? SubmittedNoteVersion { get; set; }
    public DailyCareDetails Care() => JsonSerializer.Deserialize<DailyCareDetails>(CareJson, JsonOptions) ?? new();
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
