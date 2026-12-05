using KnowledgeVineAPI.Data;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;
public sealed class PortalPhotoCleanup(PortalDbContext db,PortalPhotoStore store,TimeProvider clock){
 public async Task<int> Run(CancellationToken ct){
  var now=clock.GetUtcNow().UtcDateTime;
  var due=await db.PhotoAssets.Where(a=>a.DeletedAt==null&&(a.ExpiresAt<=now||a.RemovedAt!=null||db.PhotoPosts.Any(p=>p.Id==a.PostId&&(p.Status=="withdrawn"||((p.Status=="draft"||p.Status=="changes_requested")&&p.CreatedAt.AddHours(24)<=now))))).OrderBy(a=>a.CreatedAt).Take(100).ToArrayAsync(ct);
  var removed=0;foreach(var asset in due){ct.ThrowIfCancellationRequested();try{store.Delete(asset.Id);asset.DeletedAt=now;asset.CleanupError="";removed++;}catch(IOException){asset.CleanupError="File removal failed; retry pending";}catch(UnauthorizedAccessException){asset.CleanupError="File access denied; retry pending";}await db.SaveChangesAsync(ct);}
  // Only generated UUID directories in this private media root are eligible. Never follow links.
  foreach(var directory in Directory.EnumerateDirectories(store.Root)){
   ct.ThrowIfCancellationRequested();var name=Path.GetFileName(directory);
   if(!Guid.TryParseExact(name,"N",out var id)||new DirectoryInfo(directory).CreationTimeUtc>now.AddHours(-1)||(File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)continue;
   if(!await db.PhotoAssets.AnyAsync(a=>a.Id==id&&a.DeletedAt==null,ct)){try{store.Delete(id);}catch(IOException){}catch(UnauthorizedAccessException){}}
  }
  return removed;
 }
}
public sealed class PortalPhotoCleanupWorker(IServiceScopeFactory scopes,IConfiguration config,ILogger<PortalPhotoCleanupWorker> log):BackgroundService {
 protected override async Task ExecuteAsync(CancellationToken stoppingToken){
  if(!config.GetValue("Portal:Photos:CleanupEnabled",true))return;
  using var timer=new PeriodicTimer(TimeSpan.FromMinutes(1));
  do{try{await using var scope=scopes.CreateAsyncScope();await scope.ServiceProvider.GetRequiredService<PortalPhotoCleanup>().Run(stoppingToken);}
   catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
   catch(Exception){log.LogWarning("KnowledgeVine photo cleanup needs a retry. Expired photo access remains blocked.");}
  }while(await timer.WaitForNextTickAsync(stoppingToken));
 }
}
