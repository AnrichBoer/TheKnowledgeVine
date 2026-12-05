using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record CheckedReport(long Bytes, string Sha256, int Pages);
public sealed class ReportException(int status, string message) : Exception(message) { public int Status { get; } = status; }

public class PortalReportStore
{
    public const long MaxUpload = 10 * 1024 * 1024;
    public string Root { get; }
    private static readonly SemaphoreSlim Processing = new(1, 1);

    public PortalReportStore(IConfiguration config, IHostEnvironment environment)
    {
        var path = config["Portal:Reports:Path"];
        if (string.IsNullOrWhiteSpace(path))
        {
            if (!environment.IsDevelopment()) throw new InvalidOperationException("Configure private persistent Portal:Reports:Path.");
            path = Path.Combine(Path.GetDirectoryName(config["Portal:DataProtectionKeyPath"])!, "report-cards");
        }
        Root = Path.GetFullPath(path);
        if (Root == Path.GetPathRoot(Root) || Root.StartsWith(Path.Combine(environment.ContentRootPath, "wwwroot"), StringComparison.Ordinal))
            throw new InvalidOperationException("Reports require private dedicated storage.");
        Directory.CreateDirectory(Root); CheckDirectory(Root);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static void CheckDirectory(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Unexpected private storage link.");
    }
    public string DirectoryFor(Guid id) => Path.Combine(Root, id.ToString("N"));
    public string FileFor(Guid id) => Path.Combine(DirectoryFor(id), "report.pdf");
    public bool Exists(Guid id)
    {
        CheckDirectory(Root);
        var dir = DirectoryFor(id); if (!Directory.Exists(dir)) return false;
        CheckDirectory(dir); var path = FileFor(id);
        return File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
    }
    public virtual void Delete(Guid id)
    {
        CheckDirectory(Root); var dir = DirectoryFor(id);
        if (!Directory.Exists(dir)) return;
        CheckDirectory(dir);
        // Only our generated report directory is removed; never follow contained links.
        foreach (var entry in Directory.EnumerateFileSystemEntries(dir))
            if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0 || Directory.Exists(entry)) throw new IOException("Unexpected private report entry.");
        Directory.Delete(dir, true);
    }

    public async Task<CheckedReport> Save(Guid id, Stream input, CancellationToken ct)
    {
        if (!await Processing.WaitAsync(TimeSpan.FromSeconds(3), ct)) throw new ReportException(429, "Another report is processing. Please try again shortly.");
        var dir = DirectoryFor(id); var created = false;
        try
        {
            CheckDirectory(Root);
            if (Directory.Exists(dir)) throw new ReportException(409, "This upload is already processing. Refresh before retrying.");
            Directory.CreateDirectory(dir); created = true;
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            var source = Path.Combine(dir, "incoming");
            await using (var output = new FileStream(source, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(source, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                var buffer = new byte[81920]; long bytes = 0; int n;
                while ((n = await input.ReadAsync(buffer, ct)) > 0)
                {
                    bytes += n; if (bytes > MaxUpload) throw new ReportException(413, "Choose a PDF up to 10 MB.");
                    await output.WriteAsync(buffer.AsMemory(0, n), ct);
                }
                if (bytes == 0) throw new ReportException(400, "Choose a PDF with at least one page.");
            }
            // Launch only the validator entrypoint; never start a second web/background host.
            var processInfo = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") processInfo.ArgumentList.Add(typeof(PortalReportStore).Assembly.Location);
            processInfo.ArgumentList.Add("--report-validate"); processInfo.ArgumentList.Add(source);
            processInfo.Environment.Clear(); processInfo.Environment["DOTNET_EnableDiagnostics"] = "0";
            processInfo.Environment["DOTNET_GCHeapHardLimit"] = "10000000"; // 256 MiB managed heap, plus a hard wall-clock timeout.
            using var worker = Process.Start(processInfo) ?? throw new IOException("PDF validation unavailable.");
            var stdout = worker.StandardOutput.ReadToEndAsync(ct); var stderr = worker.StandardError.ReadToEndAsync(ct);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(20));
            try { await worker.WaitForExitAsync(deadline.Token); }
            catch (OperationCanceledException)
            {
                try { worker.Kill(true); await worker.WaitForExitAsync(CancellationToken.None); } catch (InvalidOperationException) { }
                ct.ThrowIfCancellationRequested();
                throw new ReportException(400, "This PDF could not be checked. Export a simpler PDF and try again.");
            }
            await stderr;
            if (worker.ExitCode != 0 || !int.TryParse(await stdout, out var pages) || pages is < 1 or > 50)
                throw new ReportException(400, "Choose a standard, unprotected PDF of up to 50 pages, without forms, scripts or attachments. Try exporting or printing it to PDF again.");
            await using var file = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct)); var size = file.Length;
            await file.DisposeAsync(); File.Move(source, FileFor(id));
            return new(size, hash, pages);
        }
        catch
        {
            if (created) try { Delete(id); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        finally { Processing.Release(); }
    }

    // A parser-based inspection includes compressed/indirect objects and decoded PDF names.
    // This is a conservative passive-PDF policy, not a claim to be an antivirus engine.
    public static int ValidateWorker(string[] args)
    {
        try
        {
            if (args.Length != 2) return 2;
            var bytes = File.ReadAllBytes(args[1]);
            if (bytes.Length < 20 || bytes.LongLength > MaxUpload || !bytes.AsSpan().StartsWith("%PDF-"u8)) return 2;
            var tail = System.Text.Encoding.ASCII.GetString(bytes.AsSpan(Math.Max(0, bytes.Length - 1024))).TrimEnd();
            if (!tail.EndsWith("%%EOF", StringComparison.Ordinal)) return 2;
            using var pdf = PdfDocument.Open(bytes, new ParsingOptions { UseLenientParsing = false, SkipMissingFonts = false });
            if (pdf.IsEncrypted || pdf.NumberOfPages is < 1 or > 50 || pdf.Structure.CrossReferenceTable.ObjectOffsets.Count > 20000) return 2;
            var forbidden = new HashSet<string>(StringComparer.Ordinal) { "JS", "JavaScript", "AA", "OpenAction", "AcroForm", "XFA", "EmbeddedFiles", "EmbeddedFile", "EF", "Filespec", "RichMedia", "RichMediaContent", "3D", "Launch", "SubmitForm", "ImportData", "GoToR", "GoToE", "Rendition", "Sound", "Movie", "Collection", "FFilter", "FDecodeParms" };
            var remaining = 200000;
            void Inspect(IToken token, int depth)
            {
                if (--remaining < 0 || depth > 64) throw new InvalidDataException();
                switch (token)
                {
                    case NameToken name when forbidden.Contains(name.Data): throw new InvalidDataException();
                    case DictionaryToken dictionary:
                        foreach (var item in dictionary.Data)
                        {
                            if (forbidden.Contains(item.Key)) throw new InvalidDataException();
                            Inspect(item.Value, depth + 1);
                            if (item.Key == "URI" && (item.Value is not StringToken uri || !Uri.TryCreate(uri.Data, UriKind.Absolute, out var target) || target.Scheme is not ("https" or "http" or "mailto"))) throw new InvalidDataException();
                        }
                        break;
                    case ArrayToken array: foreach (var item in array.Data) Inspect(item, depth + 1); break;
                    case StreamToken stream:
                        if (stream.StreamDictionary.ContainsKey(NameToken.Create("F"))) throw new InvalidDataException();
                        Inspect(stream.StreamDictionary, depth + 1); break;
                    case ObjectToken obj: Inspect(obj.Data, depth + 1); break;
                }
            }
            Inspect(pdf.Structure.Catalog.CatalogDictionary, 0);
            foreach (var reference in pdf.Structure.CrossReferenceTable.ObjectOffsets.Keys) Inspect(pdf.Structure.GetObject(reference), 0);
            // Parse every page as well; missing/corrupt content must not pass a header-only check.
            foreach (var page in pdf.GetPages()) if (page.Width <= 0 || page.Height <= 0 || page.Width > 14400 || page.Height > 14400) return 2;
            Console.Write(pdf.NumberOfPages); return 0;
        }
        catch { return 2; }
    }
}
