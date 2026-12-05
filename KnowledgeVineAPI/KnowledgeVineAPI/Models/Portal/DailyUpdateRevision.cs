using System.Text.Json;

namespace KnowledgeVineAPI.Models.Portal;

// Captured only by the database submission trigger. A decision never changes its content.
public sealed class DailyUpdateRevision
{
    public Guid Id { get; set; }
    public Guid DailyUpdateId { get; set; }
    public int SourceVersion { get; set; }
    public int PublicationEpoch { get; set; }
    public string ContentJson { get; set; } = "{}";
    public Guid SubmittedByUserId { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime EarliestReleaseAt { get; set; }
    public string Decision { get; set; } = "pending";
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? ReleaseAt { get; set; }
    public string Feedback { get; set; } = "";
    public int Version { get; set; }
    public bool IsBaseline { get; set; }
    private static readonly JsonSerializerOptions SnapshotOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public DailyUpdate Snapshot()
    {
        var note=JsonSerializer.Deserialize<DailyUpdate>(ContentJson,SnapshotOptions)
            ?? throw new InvalidOperationException("Missing submitted daily update.");
        // PostgreSQL JSON honours the connection timezone. DateTime deserialization of
        // an explicit offset uses the host's local kind; normalize before comparisons.
        note.CreatedAt=note.CreatedAt.ToUniversalTime(); note.UpdatedAt=note.UpdatedAt.ToUniversalTime();
        note.SharedAt=note.SharedAt?.ToUniversalTime(); note.ReleaseAt=note.ReleaseAt?.ToUniversalTime();
        return note;
    }
}
