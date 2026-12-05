namespace KnowledgeVineAPI.Services.Portal;

public static class PortalSchoolTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Johannesburg");
    public static DateOnly Date(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Zone).DateTime);
    public static DateOnly ParentNoteTarget(DateTimeOffset now)
    {
        var next=Date(now).AddDays(1);
        while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) next=next.AddDays(1);
        return next;
    }
    public static DateTimeOffset NextDay(DateTimeOffset now) => new(TimeZoneInfo.ConvertTimeToUtc(
        Date(now).AddDays(1).ToDateTime(TimeOnly.MinValue),Zone));
    public static DateOnly WeekStart(DateTimeOffset now)
    {
        var date = Date(now);
        return date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
    }
    public static DateTimeOffset WeekExpiry(DateOnly monday) => new(TimeZoneInfo.ConvertTimeToUtc(
        monday.AddDays(7).ToDateTime(TimeOnly.MinValue), Zone));
    public static DateTimeOffset NextRelease(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Zone).DateTime;
        var release = local.Date.AddHours(16);
        if (local >= release) release = release.AddDays(1);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(release, Zone));
    }
}
