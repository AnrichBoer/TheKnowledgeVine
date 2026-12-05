using KnowledgeVineAPI.Data;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed class PortalReportCleanup(PortalDbContext db, PortalReportStore store, TimeProvider clock)
{
    public async Task<int> Run(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime; var deleted = 0;
        var ids = await db.ReportCards.AsNoTracking().Where(r => r.DeletedAt == null && (r.ExpiresAt <= now || r.Status == "withdrawn" || r.Status == "expired"))
            .OrderBy(r => r.ExpiresAt).Take(50).Select(r => r.Id).ToArrayAsync(ct);
        foreach (var id in ids)
        {
            // Keep physical removal and the due-state check serialised with publication/withdrawal.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var row = await db.ReportCards.FromSqlInterpolated($"SELECT * FROM student_report_cards WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct);
            if (row == null || row.DeletedAt != null || row.ExpiresAt > now && row.Status is not ("withdrawn" or "expired")) { await tx.CommitAsync(ct); continue; }
            if (row.Status is "draft" or "published") row.Status = "expired";
            row.ActionByUserId = null; row.CleanupLastAttemptAt = now;
            try { store.Delete(row.Id); row.DeletedAt = now; row.CleanupError = ""; deleted++; }
            catch (IOException) { row.CleanupError = "File removal failed; automatic retry pending."; }
            catch (UnauthorizedAccessException) { row.CleanupError = "File access denied; automatic retry pending."; }
            await db.SaveChangesAsync(ct); await db.Entry(row).ReloadAsync(ct);
            db.ReportCardEvents.Add(new() { ReportCardId = row.Id, SourceVersion = row.Version, Kind = row.DeletedAt != null ? "deleted" : "cleanup_failed" });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        // Interrupted uploads have no DB row. Only our own UUID directories are eligible.
        foreach (var dir in Directory.EnumerateDirectories(store.Root))
        {
            ct.ThrowIfCancellationRequested();
            if (!Guid.TryParseExact(Path.GetFileName(dir), "N", out var id) || new DirectoryInfo(dir).CreationTimeUtc > now.AddHours(-1) || (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue;
            if (!await db.ReportCards.AnyAsync(r => r.Id == id && r.DeletedAt == null, ct))
                try { store.Delete(id); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return deleted;
    }
}

public sealed class PortalReportCleanupWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<PortalReportCleanupWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Portal:Reports:CleanupEnabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try { await using var scope = scopes.CreateAsyncScope(); await scope.ServiceProvider.GetRequiredService<PortalReportCleanup>().Run(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { log.LogWarning("KnowledgeVine report cleanup needs a retry. Expired report access remains blocked."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
