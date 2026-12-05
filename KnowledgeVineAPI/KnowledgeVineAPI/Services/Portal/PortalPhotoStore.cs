using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using ImageMagick;

namespace KnowledgeVineAPI.Services.Portal;
public sealed record ProcessedPhoto(int Width,int Height,long Bytes);
public sealed class PortalPhotoStore {
 public const long MaxUpload=15*1024*1024;
 public string Root {get;}
 private static readonly SemaphoreSlim Processing=new(1,1);
 public PortalPhotoStore(IConfiguration config,IHostEnvironment env){
  var path=config["Portal:Photos:Path"];
  if(string.IsNullOrWhiteSpace(path)){if(!env.IsDevelopment())throw new InvalidOperationException("Configure private persistent Portal:Photos:Path.");path=Path.Combine(Path.GetDirectoryName(config["Portal:DataProtectionKeyPath"])!,"photos");}
  Root=Path.GetFullPath(path);var web=env.ContentRootPath; if(Root.StartsWith(Path.Combine(web,"wwwroot"),StringComparison.Ordinal))throw new InvalidOperationException("Photos cannot use public web storage.");
  Directory.CreateDirectory(Root);if(!OperatingSystem.IsWindows())File.SetUnixFileMode(Root,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
 }
 public string DirectoryFor(Guid id)=>Path.Combine(Root,id.ToString("N"));
 public string FileFor(Guid id,bool thumb)=>Path.Combine(DirectoryFor(id),thumb?"thumb.jpg":"photo.jpg");
 public void Delete(Guid id){var dir=DirectoryFor(id);if(!Directory.Exists(dir))return;if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected media link");Directory.Delete(dir,true);}
 public async Task<(ProcessedPhoto Image,string Hash)> Process(Guid id,Stream input,CancellationToken ct){
  if(!await Processing.WaitAsync(TimeSpan.FromSeconds(3),ct))throw new PhotoException(429,"Another photo is processing. Please try again shortly.");
  var dir=DirectoryFor(id);try{
   if(Directory.Exists(dir))throw new PhotoException(409,"This photo upload is already in progress. Refresh before retrying.");
   Directory.CreateDirectory(dir);var source=Path.Combine(dir,"incoming");
   await using(var target=new FileStream(source,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    var buffer=new byte[81920];long count=0;int n;while((n=await input.ReadAsync(buffer,ct))>0){count+=n;if(count>MaxUpload)throw new PhotoException(413,"Choose a photo smaller than 15 MB.");await target.WriteAsync(buffer.AsMemory(0,n),ct);}
   }
   var hash=Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(source,ct)));
   var psi=new ProcessStartInfo(Environment.ProcessPath!){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false};
   if(Path.GetFileNameWithoutExtension(Environment.ProcessPath)=="dotnet")psi.ArgumentList.Add(typeof(PortalPhotoStore).Assembly.Location);
   psi.ArgumentList.Add("--photo-process");psi.ArgumentList.Add(dir);
   // The decoder has no school credentials and a hard process timeout; no shell is used.
   psi.Environment.Clear();psi.Environment["DOTNET_EnableDiagnostics"]="0";psi.Environment["TMPDIR"]=dir;
   using var process=System.Diagnostics.Process.Start(psi)??throw new IOException("Image worker unavailable");
   var stdout=process.StandardOutput.ReadToEndAsync(ct);var stderr=process.StandardError.ReadToEndAsync(ct);
   using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(20));
   try{await process.WaitForExitAsync(deadline.Token);}catch(OperationCanceledException){try{process.Kill(true);await process.WaitForExitAsync(CancellationToken.None);}catch(InvalidOperationException){}throw new PhotoException(400,"This photo could not be processed. Try a smaller JPEG or another photo.");}
   await stderr;if(process.ExitCode!=0)throw new PhotoException(400,"Choose a valid still JPEG, PNG, WebP or HEIC photo, up to 15 MB and 50 megapixels.");
   var result=JsonSerializer.Deserialize<ProcessedPhoto>(await stdout)??throw new IOException("Invalid image result");File.Delete(source);return(result,hash);
  }catch{Delete(id);throw;}finally{Processing.Release();}
 }
 public static int RunWorker(string[] args){
  try{
   if(args.Length!=2)return 2;var dir=Path.GetFullPath(args[1]);var data=File.ReadAllBytes(Path.Combine(dir,"incoming"));if(data.Length is 0 || data.LongLength>MaxUpload)return 2;
   MagickFormat format;
   if(data.Length>3 && data[0]==255&&data[1]==216&&data[2]==255)format=MagickFormat.Jpeg;
   else if(data.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}))format=MagickFormat.Png;
   else if(data.Length>12&&System.Text.Encoding.ASCII.GetString(data,0,4)=="RIFF"&&System.Text.Encoding.ASCII.GetString(data,8,4)=="WEBP")format=MagickFormat.WebP;
   else if(data.Length>12&&System.Text.Encoding.ASCII.GetString(data,4,4)=="ftyp"&&new[]{"heic","heix","hevc","hevx","mif1"}.Contains(System.Text.Encoding.ASCII.GetString(data,8,4)))format=MagickFormat.Heic;
   else return 2;
   ResourceLimits.Memory=256UL*1024*1024;ResourceLimits.Disk=0;ResourceLimits.Thread=1;ResourceLimits.Width=12000;ResourceLimits.Height=12000;ResourceLimits.ListLength=2;ResourceLimits.Time=15;
   var settings=new MagickReadSettings{Format=format};if(format==MagickFormat.Heic)settings.FrameCount=1;
   var info=new MagickImageInfo(data,settings);if((ulong)info.Width*info.Height>50_000_000)return 2;
   using var images=new MagickImageCollection();
   // HEIF containers may include thumbnails/depth/alternate stills. Extract only the primary still.
   if(format==MagickFormat.Heic)images.Add(new MagickImage(data,settings));else images.Read(data,settings);
   if(images.Count!=1)return 2;var image=images[0];
   if((ulong)image.Width*image.Height>50_000_000)return 2;
   image.AutoOrient();image.ColorSpace=ColorSpace.sRGB;image.BackgroundColor=MagickColors.White;image.Alpha(AlphaAction.Remove);image.Strip();
   image.Resize(new MagickGeometry(2560,2560){Greater=true});image.Quality=88;image.Format=MagickFormat.Jpeg;image.Write(Path.Combine(dir,"photo.jpg"));
   var width=(int)image.Width;var height=(int)image.Height;image.Resize(new MagickGeometry(640,640){Greater=true});image.Quality=80;image.Write(Path.Combine(dir,"thumb.jpg"));
   var bytes=new FileInfo(Path.Combine(dir,"photo.jpg")).Length+new FileInfo(Path.Combine(dir,"thumb.jpg")).Length;
   Console.Write(JsonSerializer.Serialize(new ProcessedPhoto(width,height,bytes)));return 0;
  }catch{return 2;}
 }
}
public sealed class PhotoException(int status,string message):Exception(message){public int Status {get;}=status;}
