using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace FileTool.Core;

public enum TargetKind { File, Folder, Both }
public enum TransferAction { Copy, Move, List }
public enum DuplicatePolicy { Skip, Overwrite, Rename }

public sealed class TransferJob
{
    public List<string> Sources { get; init; } = new();
    public string Destination { get; init; } = "";
    public NameMatcher Matcher { get; init; } = new(NameMode.Contains, Array.Empty<string>());
    public DateFilter Date { get; init; } = new();
    public TargetKind Target { get; init; } = TargetKind.File;
    public TransferAction Action { get; init; } = TransferAction.Copy;
    public DuplicatePolicy OnDuplicate { get; init; } = DuplicatePolicy.Skip;
    public bool KeepTree { get; init; } = true;
    public bool Recursive { get; init; } = true;
    public int ScanThreads { get; init; } = 4;
    public int IoThreads { get; init; } = 8;
    public string LogDir { get; init; } = "logs";
}

public sealed class TransferStats
{
    private long _scannedFiles, _scannedDirs, _matched, _done, _skipped, _errors, _bytes;
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    public long ScannedFiles => Interlocked.Read(ref _scannedFiles);
    public long ScannedDirs => Interlocked.Read(ref _scannedDirs);
    public long Matched => Interlocked.Read(ref _matched);
    public long Done => Interlocked.Read(ref _done);
    public long Skipped => Interlocked.Read(ref _skipped);
    public long Errors => Interlocked.Read(ref _errors);
    public long BytesDone => Interlocked.Read(ref _bytes);
    public bool Cancelled { get; internal set; }
    public bool Finished { get; internal set; }
    public string Phase { get; internal set; } = "";
    public string LogPath { get; internal set; } = "";
    public TimeSpan Elapsed => _sw.Elapsed;
    internal void AddFile() => Interlocked.Increment(ref _scannedFiles);
    internal void AddDir() => Interlocked.Increment(ref _scannedDirs);
    internal void AddMatched() => Interlocked.Increment(ref _matched);
    internal void AddDone(long bytes) { Interlocked.Increment(ref _done); Interlocked.Add(ref _bytes, bytes); }
    internal void AddSkipped() => Interlocked.Increment(ref _skipped);
    internal void AddError() => Interlocked.Increment(ref _errors);
    internal void Stop() => _sw.Stop();
}

/// <summary>Quét song song + Copy/Move streaming: vừa quét vừa xử lý, không giữ danh sách trong RAM.</summary>
public sealed class TransferEngine
{
    private const int QueueMax = 20000;
    private readonly ConcurrentQueue<(long Seq, string Line)> _recent = new();
    private long _seq;
    public TransferStats Stats { get; private set; } = new();
    public bool Running { get; private set; }
    private readonly ConcurrentDictionary<string, byte> _handledDirs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Các dòng nhật ký có số thứ tự lớn hơn afterSeq (để UI cập nhật dần).</summary>
    public List<(long Seq, string Line)> RecentSince(long afterSeq) =>
        _recent.Where(x => x.Seq > afterSeq).ToList();

    private void Push(string line)
    {
        _recent.Enqueue((Interlocked.Increment(ref _seq), line));
        while (_recent.Count > 3000) _recent.TryDequeue(out _);
    }

    private readonly record struct Item(bool IsDir, string Src, string Dst, long Size);
    private readonly record struct LogRow(string Type, string Status, string Src, string Dst, long Size, string Msg);

    public async Task<TransferStats> RunAsync(TransferJob job, CancellationToken ct = default)
    {
        var st = Stats = new TransferStats();
        Running = true;
        _handledDirs.Clear();
        try
        {
            if (job.Action != TransferAction.List && string.IsNullOrWhiteSpace(job.Destination))
                throw new ArgumentException("Chưa nhập thư mục đích");
            // Không có điều kiện tên thì chỉ xét file (tránh copy nguyên cây folder gốc)
            var target = job.Matcher.IsActive ? job.Target : TargetKind.File;
            var destNorm = string.IsNullOrWhiteSpace(job.Destination) ? null : Norm(job.Destination);

            Directory.CreateDirectory(job.LogDir);
            st.LogPath = Path.Combine(job.LogDir, $"{DateTime.Now:yyyyMMdd_HHmmss}_{job.Action.ToString().ToLowerInvariant()}.csv");
            var logCh = Channel.CreateUnbounded<LogRow>();
            var writer = Task.Run(() => WriteLog(st.LogPath, logCh.Reader));
            void Log(string type, string status, string src, string dst = "", long size = 0, string msg = "")
            {
                logCh.Writer.TryWrite(new LogRow(type, status, src, dst, size, msg));
                Push($"[{status}] {src}" + (dst.Length > 0 ? $" -> {dst}" : "") + (msg.Length > 0 ? $"  ({msg})" : ""));
            }

            var roots = job.Sources.Select(s => s.Trim().Trim('"')).Where(s => s.Length > 0).ToList();
            var valid = new List<string>();
            foreach (var r in roots)
            {
                if (Directory.Exists(r)) valid.Add(r);
                else { Log("dir", "ERROR", r, msg: "Không tồn tại / 不存在"); st.AddError(); }
            }

            // Chọn cả Folder và File: chạy XONG toàn bộ folder rồi mới sang file
            var phases = target == TargetKind.Both
                ? new[] { (File: false, Dir: true, Name: "folder (1/2)"), (File: true, Dir: false, Name: "file (2/2)") }
                : new[] { (File: target == TargetKind.File, Dir: target == TargetKind.Folder, Name: target == TargetKind.Folder ? "folder" : "file") };

            foreach (var ph in phases)
            {
                if (ct.IsCancellationRequested) break;
                st.Phase = ph.Name;
                await RunPhase(job, st, valid, ph.File, ph.Dir, destNorm, Log, ct);
            }
            logCh.Writer.Complete();
            await writer;
            st.Cancelled = ct.IsCancellationRequested;
            return st;
        }
        finally
        {
            Stats.Finished = true; Stats.Stop(); Running = false;
        }
    }

    private static string Norm(string p) => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private async Task RunPhase(TransferJob job, TransferStats st, List<string> roots, bool wantFile, bool wantDir,
        string? destNorm, Action<string, string, string, string, long, string> log, CancellationToken ct)
    {
        var io = Channel.CreateBounded<Item>(new BoundedChannelOptions(QueueMax) { SingleWriter = false });
        var dirs = Channel.CreateUnbounded<(string Path, string Root)>();
        long pending = 0;
        void Enqueue(string path, string root) { Interlocked.Increment(ref pending); dirs.Writer.TryWrite((path, root)); }
        void Finish() { if (Interlocked.Decrement(ref pending) == 0) dirs.Writer.TryComplete(); }

        string DestOf(string src, string root) =>
            job.KeepTree ? Path.Combine(job.Destination, Path.GetRelativePath(root, src))
                         : Path.Combine(job.Destination, Path.GetFileName(src));

        var ioTasks = Enumerable.Range(0, Math.Max(1, job.IoThreads)).Select(_ => Task.Run(async () =>
        {
            await foreach (var it in io.Reader.ReadAllAsync())
            {
                if (ct.IsCancellationRequested) continue;
                if (job.Action == TransferAction.List) { log(it.IsDir ? "dir" : "file", "LIST", it.Src, "", it.Size, ""); st.AddDone(0); continue; }
                try
                {
                    var (status, dst, msg) = it.IsDir ? DoDir(it.Src, it.Dst, job) : DoFile(it.Src, it.Dst, job);
                    if (status == "SKIP") st.AddSkipped(); else st.AddDone(it.Size);
                    log(it.IsDir ? "dir" : "file", status, it.Src, dst, it.Size, msg);
                }
                catch (Exception ex)
                {
                    st.AddError();
                    log(it.IsDir ? "dir" : "file", "ERROR", it.Src, it.Dst, it.Size, ex.Message);
                }
            }
        })).ToList();

        var scanTasks = Enumerable.Range(0, Math.Max(1, job.ScanThreads)).Select(_ => Task.Run(async () =>
        {
            await foreach (var (path, root) in dirs.Reader.ReadAllAsync())
            {
                try
                {
                    if (ct.IsCancellationRequested) continue;
                    foreach (var e in new DirectoryInfo(path).EnumerateFileSystemInfos())
                    {
                        if (ct.IsCancellationRequested) break;
                        if ((e.Attributes & FileAttributes.ReparsePoint) != 0 && e is DirectoryInfo) continue;
                        if (e is DirectoryInfo di)
                        {
                            if (destNorm != null && string.Equals(Norm(di.FullName), destNorm, StringComparison.OrdinalIgnoreCase)) continue;
                            if (!wantDir && _handledDirs.ContainsKey(di.FullName)) continue; // folder đã xử lý ở giai đoạn 1
                            st.AddDir();
                            if (wantDir && job.Matcher.Match(di.Name, true) && job.Date.Match(di))
                            {
                                st.AddMatched();
                                _handledDirs[di.FullName] = 0;
                                await io.Writer.WriteAsync(new Item(true, di.FullName, DestOf(di.FullName, root), 0), ct);
                                continue; // đã lấy cả folder, không chui vào nữa
                            }
                            if (job.Recursive) Enqueue(di.FullName, root);
                        }
                        else if (e is FileInfo fi)
                        {
                            st.AddFile();
                            if (!wantFile || !job.Matcher.Match(fi.Name) || !job.Date.Match(fi)) continue;
                            st.AddMatched();
                            await io.Writer.WriteAsync(new Item(false, fi.FullName, DestOf(fi.FullName, root), fi.Length), ct);
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    st.AddError();
                    log("dir", "ERROR", path, "", 0, ex.Message);
                }
                finally { Finish(); }
            }
        })).ToList();

        if (roots.Count == 0) dirs.Writer.TryComplete();
        else foreach (var r in roots) Enqueue(r, r);

        await Task.WhenAll(scanTasks);
        io.Writer.Complete();
        await Task.WhenAll(ioTasks);
    }

    // ------------------------------------------------------------ file ops
    private static string Unique(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? "";
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 1; ; i++)
        {
            var cand = Path.Combine(dir, $"{name}({i}){ext}");
            if (!File.Exists(cand) && !Directory.Exists(cand)) return cand;
        }
    }

    private static (string Status, string Dst, string Msg) DoFile(string src, string dst, TransferJob job)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst) ?? ".");
        bool overwrite = false;
        if (File.Exists(dst))
        {
            switch (job.OnDuplicate)
            {
                case DuplicatePolicy.Skip: return ("SKIP", dst, "đã tồn tại");
                case DuplicatePolicy.Rename: dst = Unique(dst); break;
                default: overwrite = true; break;
            }
        }
        if (job.Action == TransferAction.Move) { File.Move(src, dst, overwrite); return ("MOVE", dst, ""); }
        File.Copy(src, dst, overwrite);
        return ("COPY", dst, "");
    }

    private static (string Status, string Dst, string Msg) DoDir(string src, string dst, TransferJob job)
    {
        if (Directory.Exists(dst) && job.OnDuplicate == DuplicatePolicy.Rename) dst = Unique(dst);
        bool move = job.Action == TransferAction.Move;
        if (move && !Directory.Exists(dst))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst) ?? ".");
            try { Directory.Move(src, dst); return ("MOVE", dst, "folder"); }
            catch (IOException) { /* khác ổ đĩa: rơi xuống copy + xóa */ }
        }
        CopyTree(src, dst, job.OnDuplicate == DuplicatePolicy.Overwrite);
        if (move) Directory.Delete(src, true);
        return (move ? "MOVE" : "COPY", dst, "folder");
    }

    private static void CopyTree(string src, string dst, bool overwrite)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.EnumerateFiles(src))
        {
            var d = Path.Combine(dst, Path.GetFileName(f));
            if (File.Exists(d) && !overwrite) continue;
            File.Copy(f, d, overwrite);
        }
        foreach (var sub in Directory.EnumerateDirectories(src))
            CopyTree(sub, Path.Combine(dst, Path.GetFileName(sub)), overwrite);
    }

    private static async Task WriteLog(string path, ChannelReader<LogRow> reader)
    {
        await using var w = new StreamWriter(path, false, new UTF8Encoding(true));
        await w.WriteLineAsync("time,type,status,source,destination,size,message");
        int n = 0;
        await foreach (var r in reader.ReadAllAsync())
        {
            await w.WriteLineAsync(string.Join(",",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), r.Type, r.Status,
                Csv.Quote(r.Src), Csv.Quote(r.Dst), r.Size, Csv.Quote(r.Msg)));
            if (++n % 500 == 0) await w.FlushAsync();
        }
    }
}

internal static class Csv
{
    public static string Quote(string s) =>
        s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
