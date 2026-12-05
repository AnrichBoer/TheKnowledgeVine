using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed class ReportUploadInput
{
    public Guid RequestId { get; set; }
    public Guid StudentId { get; set; }
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [Range(2000, 2100)] public int AcademicYear { get; set; }
    [Range(1, 4)] public int Term { get; set; }
    public Guid? ReplacesReportId { get; set; }
    public int? ExpectedReplacedVersion { get; set; }
}
public sealed record ReportActionInput(int ExpectedVersion, Guid? ConfirmedStudentId = null, string? ConfirmedSha256 = null, int? ExpectedReplacedVersion = null);
public sealed record ReportTitleInput(int ExpectedVersion, [Required, StringLength(120)] string Title);
public sealed record ReportStudent(Guid Id, string Name, bool IsActive);
public sealed record ReportCardView(Guid Id, Guid StudentId, string StudentName, string Title, int AcademicYear, int Term,
    string Status, int Version, string Filename, long ByteSize, int PageCount, string Sha256,
    DateTime UploadedAt, DateTime? PublishedAt, DateTime? FirstPublishedAt, DateTime ExpiresAt,
    Guid? ReplacesReportId, bool FileAvailable, bool CanReplace, string CleanupError);
public sealed record ReportWindow(DateTimeOffset ServerTime, int AcademicYear, int Term, ReportStudent[] Children, ReportCardView[] Reports, int CleanupPending = 0);
public sealed record ReportMedia(string Path, string Filename);

public sealed class PortalReportService(PortalDbContext db, TimeProvider clock, PortalReportStore store)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static ReportException Missing() => new(404, "This report is unavailable, expired or your access changed. Refresh the page.");
    private static ReportException Conflict() => new(409, "This report changed. Refresh and check the latest version before continuing.");
    private Task<bool> Ready(Guid actor, string role, CancellationToken ct) =>
        (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id
         where u.Id == actor && u.IsActive && u.EmailConfirmed && u.PasswordHash != null && u.PasswordHash != "" && r.Name == role select u.Id).AnyAsync(ct);
    private async Task Require(Guid actor, string role, CancellationToken ct) { if (!await Ready(actor, role, ct)) throw new ReportException(403, "Active portal access is required."); }
    private IQueryable<Student> Family(Guid actor) => db.Students.AsNoTracking().Where(s => s.IsActive && db.ParentStudents.Any(p => p.StudentId == s.Id && p.ParentUserId == actor));
    private async Task LockActor(Guid actor, CancellationToken ct)
    {
        await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
        await Require(actor, "Admin", ct);
    }
    private Task PeriodLock(Guid child, int year, int term, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(hashtextextended({$"report:{child}:{year}:{term}"},9231))", ct);
    private IQueryable<StudentReportCard> Period(Guid child, int year, int term) => db.ReportCards.Where(r => r.StudentId == child && r.AcademicYear == year && r.Term == term);
    private void Event(StudentReportCard row, string kind, Guid? actor = null) => db.ReportCardEvents.Add(new() { ReportCardId = row.Id, SourceVersion = row.Version, Kind = kind, ActorUserId = actor });
    private async Task Persist(StudentReportCard row, string kind, Guid? actor, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct); await db.Entry(row).ReloadAsync(ct);
        Event(row, kind, actor); await db.SaveChangesAsync(ct);
    }
    private async Task<ReportCardView> Card(StudentReportCard r, bool admin, CancellationToken ct)
    {
        var name = await db.Students.Where(s => s.Id == r.StudentId).Select(s => s.FirstName + " " + s.LastName).SingleAsync(ct);
        var available = r.DeletedAt == null && r.Status is "draft" or "published" && r.ExpiresAt > Now && store.Exists(r.Id);
        var latest = r.FirstPublishedAt != null && !await db.ReportCards.AnyAsync(x => x.ReplacesReportId == r.Id && x.FirstPublishedAt != null, ct);
        return new(r.Id, r.StudentId, name, r.Title, r.AcademicYear, r.Term, r.Status is "draft" or "published" && r.ExpiresAt <= Now ? "expired" : r.Status,
            r.Version, admin ? r.OriginalFilename : DownloadName(r), r.ByteSize, r.PageCount, r.Sha256, r.UploadedAt, r.PublishedAt, r.FirstPublishedAt, r.ExpiresAt,
            admin ? r.ReplacesReportId : null, available, admin && latest && r.ExpiresAt > Now && r.Status is "published" or "withdrawn"
                && await db.Students.AnyAsync(s => s.Id == r.StudentId && s.IsActive, ct), admin ? r.CleanupError : "");
    }
    private static string DownloadName(StudentReportCard r) => $"KnowledgeVine-{r.AcademicYear}-Term-{r.Term}.pdf";

    public async Task<ReportWindow> List(Guid actor, bool admin, int? year, int? term, CancellationToken ct)
    {
        await Require(actor, admin ? "Admin" : "Parent", ct);
        var local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "Africa/Johannesburg");
        var y = year ?? local.Year; var t = term ?? (local.Month - 1) / 3 + 1;
        if (y is < 2000 or > 2100 || t is < 1 or > 4) throw new ReportException(400, "Choose a valid report year and term.");
        var students = admin ? db.Students.AsNoTracking().Where(s => s.IsActive || db.ReportCards.Any(r => r.StudentId == s.Id && r.AcademicYear == y && r.Term == t)) : Family(actor);
        var children = await students.OrderBy(s => s.FirstName).ThenBy(s => s.LastName).Select(s => new ReportStudent(s.Id, s.FirstName + " " + s.LastName, s.IsActive)).ToArrayAsync(ct);
        var query = db.ReportCards.AsNoTracking();
        if (admin) query = query.Where(r => r.AcademicYear == y && r.Term == t);
        else query = query.Where(r => r.Status == "published" && r.PublishedAt != null && r.PublishedAt <= Now && r.ExpiresAt > Now && r.DeletedAt == null && Family(actor).Any(s => s.Id == r.StudentId));
        var rows = await query.OrderByDescending(r => r.UploadedAt).ThenBy(r => r.Id).Take(500).ToArrayAsync(ct);
        var cards = new List<ReportCardView>();
        foreach (var row in rows) { var card = await Card(row, admin, ct); if (admin || card.FileAvailable) cards.Add(card); }
        var pending = admin ? await db.ReportCards.CountAsync(r => r.DeletedAt == null && (r.ExpiresAt <= Now || r.Status == "withdrawn" || r.Status == "expired"), ct) : 0;
        return new(clock.GetUtcNow(), y, t, children, cards.ToArray(), pending);
    }

    public async Task<ReportCardView> Upload(Guid actor, ReportUploadInput input, IFormFile file, CancellationToken ct)
    {
        await Require(actor, "Admin", ct);
        if (input.RequestId == Guid.Empty || input.StudentId == Guid.Empty || string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 120 || input.AcademicYear is < 2000 or > 2100 || input.Term is < 1 or > 4)
            throw new ReportException(400, "Choose a student, year, term and report title (up to 120 characters).");
        if (file.Length is < 1 or > PortalReportStore.MaxUpload) throw new ReportException(413, "Choose a PDF up to 10 MB.");
        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase) || file.ContentType is not ("application/pdf" or "application/octet-stream"))
            throw new ReportException(400, "Choose a PDF report. Other file types are not supported.");
        var filename = Path.GetFileName(file.FileName.Replace('\\', '/'));
        filename = new string(filename.Where(c => !char.IsControl(c)).ToArray()); if (filename.Length > 180) filename = filename[..176] + ".pdf";
        await using var tx = await db.Database.BeginTransactionAsync(ct); await LockActor(actor, ct);
        // Serialise quota accounting, retry IDs and upload reservations across API processes.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(9231,1)", ct);
        await PeriodLock(input.StudentId, input.AcademicYear, input.Term, ct);
        var student = await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={input.StudentId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
        if (student == null || !student.IsActive) throw Missing();
        var existing = await db.ReportCards.SingleOrDefaultAsync(r => r.Id == input.RequestId, ct);
        if (existing != null)
        {
            if (existing.UploadedByUserId != actor || existing.StudentId != input.StudentId || existing.Title != input.Title.Trim() || existing.AcademicYear != input.AcademicYear || existing.Term != input.Term || existing.ReplacesReportId != input.ReplacesReportId || existing.DeletedAt != null || existing.ExpiresAt <= Now || existing.Status != "draft") throw Conflict();
            await using var source = file.OpenReadStream(); var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(source, ct));
            if (hash != existing.Sha256 || !store.Exists(existing.Id)) throw Conflict();
            var repeat = await Card(existing, true, ct); await tx.CommitAsync(ct); return repeat;
        }
        var prior = await Period(input.StudentId, input.AcademicYear, input.Term).Where(r => r.FirstPublishedAt != null).OrderByDescending(r => r.PublishedAt).ThenByDescending(r => r.UploadedAt).FirstOrDefaultAsync(ct);
        if (prior != null)
        {
            if (input.ReplacesReportId != prior.Id || input.ExpectedReplacedVersion != prior.Version || prior.ExpiresAt <= Now || prior.Status is not ("published" or "withdrawn"))
                throw new ReportException(409, "A report has already been published for this term. Use Replace on its latest available version; an expired report cannot start a new download window.");
        }
        else if (input.ReplacesReportId != null) throw Conflict();
        if (await Period(input.StudentId, input.AcademicYear, input.Term).AnyAsync(r => r.Status == "draft" && r.ExpiresAt > Now, ct))
            throw new ReportException(409, "A draft already exists for this student and term. Continue or discard that draft first.");
        if (await db.ReportCards.CountAsync(r => r.DeletedAt == null, ct) >= 200 || (await db.ReportCards.Where(r => r.DeletedAt == null).SumAsync(r => (long?)r.ByteSize, ct) ?? 0) > 512L * 1024 * 1024 - PortalReportStore.MaxUpload)
            throw new ReportException(507, "Report storage is full. Check expired-file cleanup before uploading more.");
        var created = false;
        try
        {
            await using var inputStream = file.OpenReadStream(); var checkedFile = await store.Save(input.RequestId, inputStream, ct); created = true;
            if (prior != null && prior.ExpiresAt <= Now) throw Missing();
            var row = new StudentReportCard { Id = input.RequestId, StudentId = input.StudentId, Title = input.Title.Trim(), AcademicYear = input.AcademicYear, Term = input.Term,
                OriginalFilename = filename, ByteSize = checkedFile.Bytes, Sha256 = checkedFile.Sha256, PageCount = checkedFile.Pages,
                UploadedByUserId = actor, ActionByUserId = actor, ReplacesReportId = input.ReplacesReportId };
            db.ReportCards.Add(row); await Persist(row, "uploaded", actor, ct); await tx.CommitAsync(ct); return await Card(row, true, ct);
        }
        catch
        {
            if (created) try { store.Delete(input.RequestId); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    private async Task<StudentReportCard> Locked(Guid actor, Guid id, int version, CancellationToken ct)
    {
        await LockActor(actor, ct);
        var info = await db.ReportCards.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw Missing();
        await PeriodLock(info.StudentId, info.AcademicYear, info.Term, ct);
        var row = await db.ReportCards.FromSqlInterpolated($"SELECT * FROM student_report_cards WHERE id={id} FOR UPDATE").SingleAsync(ct);
        if (version < 1 || row.Version != version) throw Conflict(); return row;
    }
    public async Task<ReportCardView> Publish(Guid actor, Guid id, ReportActionInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); var row = await Locked(actor, id, input.ExpectedVersion, ct);
        if (row.Status != "draft" || row.ExpiresAt <= Now || row.DeletedAt != null) throw Missing();
        if (input.ConfirmedStudentId != row.StudentId || input.ConfirmedSha256 != row.Sha256) throw new ReportException(400, "Preview this exact PDF and confirm that it belongs to the selected student.");
        var student = await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={row.StudentId} FOR SHARE").AsNoTracking().SingleAsync(ct);
        if (!student.IsActive) throw Missing();
        if (!store.Exists(row.Id)) throw new ReportException(409, "The PDF is missing. Discard this draft and upload it again.");
        await using (var file = File.OpenRead(store.FileFor(row.Id)))
            if (file.Length != row.ByteSize || Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct)) != row.Sha256) throw new ReportException(409, "The PDF changed. Discard this draft and upload it again.");
        if (row.ReplacesReportId is Guid predecessor)
        {
            var previous = await db.ReportCards.FromSqlInterpolated($"SELECT * FROM student_report_cards WHERE id={predecessor} FOR UPDATE").SingleAsync(ct);
            if (input.ExpectedReplacedVersion != previous.Version || previous.ExpiresAt <= Now || previous.Status is not ("published" or "withdrawn")
                || await db.ReportCards.AnyAsync(r => r.ReplacesReportId == previous.Id && r.FirstPublishedAt != null, ct)) throw Conflict();
            if (previous.Status == "published") { previous.Status = "withdrawn"; previous.ActionByUserId = actor; await Persist(previous, "replaced", actor, ct); }
        }
        row.Status = "published"; row.ActionByUserId = actor; row.PublishedByUserId = actor;
        await Persist(row, "published", actor, ct); await tx.CommitAsync(ct); return await Card(row, true, ct);
    }
    public async Task<ReportCardView> Withdraw(Guid actor, Guid id, int version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); var row = await Locked(actor, id, version, ct);
        if (row.DeletedAt != null || row.ExpiresAt <= Now || row.Status is not ("draft" or "published")) throw Missing();
        row.Status = "withdrawn"; row.ActionByUserId = actor; await Persist(row, "withdrawn", actor, ct);
        await tx.CommitAsync(ct); return await Card(row, true, ct);
    }
    public async Task<ReportCardView> Title(Guid actor, Guid id, ReportTitleInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 120) throw new ReportException(400, "Enter a report title up to 120 characters.");
        await using var tx = await db.Database.BeginTransactionAsync(ct); var row = await Locked(actor, id, input.ExpectedVersion, ct);
        if (row.Status != "draft" || row.ExpiresAt <= Now || row.DeletedAt != null) throw Missing();
        row.Title = input.Title.Trim(); row.ActionByUserId = actor; await Persist(row, "title_changed", actor, ct);
        await tx.CommitAsync(ct); return await Card(row, true, ct);
    }
    public async Task<ReportMedia> Media(Guid actor, Guid id, CancellationToken ct)
    {
        var row = await db.ReportCards.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id && r.DeletedAt == null && r.ExpiresAt > Now && (r.Status == "draft" || r.Status == "published"), ct) ?? throw Missing();
        if (!await Ready(actor, "Admin", ct) && !(await Ready(actor, "Parent", ct) && row.Status == "published" && row.PublishedAt <= Now && await Family(actor).AnyAsync(s => s.Id == row.StudentId, ct))) throw Missing();
        if (!store.Exists(id)) throw Missing(); return new(store.FileFor(id), DownloadName(row));
    }
}
