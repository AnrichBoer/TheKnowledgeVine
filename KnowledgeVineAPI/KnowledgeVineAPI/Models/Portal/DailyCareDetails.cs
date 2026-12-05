using System.Globalization;
using System.Text.Json.Serialization;

namespace KnowledgeVineAPI.Models.Portal;

// The paper's optional observations. Empty values mean "not recorded", never "no".
public sealed record DailyCareDetails
{
    public string[] Potty { get; init; } = [];
    public int? ChangesVisits { get; init; }
    public string PottyNotes { get; init; } = "";
    public string? Breakfast { get; init; }
    public string? Snack { get; init; }
    public string? Lunch { get; init; }
    public string[] Moods { get; init; } = [];
    public string MoodOther { get; init; } = "";
    public string? Nap { get; init; }
    public string? NapStart { get; init; }
    public string? NapEnd { get; init; }

    [JsonIgnore] public bool HasDetails => (Potty?.Length ?? 0) > 0 || ChangesVisits.HasValue
        || !string.IsNullOrWhiteSpace(PottyNotes) || Breakfast != null || Snack != null || Lunch != null
        || (Moods?.Length ?? 0) > 0 || Nap != null;

    public string? Validate(bool sharing)
    {
        if (Potty == null || Potty.Length > 4 || Potty.Any(x => x is not ("dry" or "wet" or "bm" or "toilet"))
            || Potty.Distinct().Count() != Potty.Length) return "Choose valid potty / nappy observations.";
        if (ChangesVisits is < 0 or > 99) return "Changes / visits must be a whole number from 0 to 99.";
        if (PottyNotes == null || PottyNotes.Length > 300) return "Keep potty / nappy notes within 300 characters.";
        if (new[] { Breakfast, Snack, Lunch }.Any(x => x is not (null or "all" or "some" or "little_none")))
            return "Choose one food option per meal, or leave it not recorded.";
        if (Moods == null || Moods.Length > 5 || Moods.Any(x => x is not ("happy" or "calm" or "tired" or "upset" or "other"))
            || Moods.Distinct().Count() != Moods.Length) return "Choose valid mood observations.";
        if (MoodOther == null || MoodOther.Length > 120 || (!Moods.Contains("other") && !string.IsNullOrWhiteSpace(MoodOther)))
            return "Use Other to describe an additional mood, within 120 characters.";
        if (Nap is not (null or "no_nap" or "slept")) return "Choose a valid nap option, or leave it not recorded.";
        var start = string.IsNullOrEmpty(NapStart) ? null : NapStart;
        var end = string.IsNullOrEmpty(NapEnd) ? null : NapEnd;
        if (Nap != "slept" && (start != null || end != null)) return "Nap times apply only when Slept is selected.";
        if (new[] { start, end }.Any(x => x != null && !TimeOnly.TryParseExact(x, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            return "Enter nap times using hours and minutes.";
        if (start != null && end != null && string.CompareOrdinal(end, start) <= 0)
            return "Nap end time must be later than its start time on the same school day.";
        if (sharing && (start == null) != (end == null)) return "Complete both nap times, or leave both blank before sharing.";
        return null;
    }

    public void CopyTo(DailyUpdate note)
    {
        note.PottyChecks = Potty.ToArray(); note.ChangesVisits = ChangesVisits; note.PottyNotes = PottyNotes.Trim();
        note.Breakfast = Breakfast; note.Snack = Snack; note.Lunch = Lunch;
        note.Moods = Moods.ToArray(); note.MoodOther = MoodOther.Trim(); note.NapStatus = Nap;
        note.NapStart = string.IsNullOrEmpty(NapStart) ? null : NapStart;
        note.NapEnd = string.IsNullOrEmpty(NapEnd) ? null : NapEnd;
    }

    public static DailyCareDetails From(DailyUpdate note) => new()
    {
        Potty = note.PottyChecks.ToArray(), ChangesVisits = note.ChangesVisits, PottyNotes = note.PottyNotes,
        Breakfast = note.Breakfast, Snack = note.Snack, Lunch = note.Lunch,
        Moods = note.Moods.ToArray(), MoodOther = note.MoodOther, Nap = note.NapStatus,
        NapStart = note.NapStart, NapEnd = note.NapEnd
    };
}
