using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace FileTool.Core;

public enum ScopeMode { Folder, File }
public enum MatchMode { Exact, Contains }

/// <summary>Phạm vi file cần đọc. Folder: folder có tên CHỨA 1 trong Names → đọc mọi file ngay trong folder.
/// File: quét mọi file (đệ quy), có Names thì tên file phải CHỨA 1 trong Names.</summary>
public sealed class FileScope
{
    public List<string> Roots { get; init; } = new();
    public ScopeMode Mode { get; init; } = ScopeMode.File;
    public List<string> Names { get; init; } = new();
    public string[] Exts { get; init; } = { ".csv", ".txt", ".xlsx", ".xls" };
    public DateFilter Date { get; init; } = new();
}

public static class FileFinder
{
    public static List<string> Find(FileScope scope, CancellationToken ct = default, Action<int>? onFound = null, int threads = 4)
    {
        var names = scope.Names.Select(n => n.Trim().ToLowerInvariant()).Where(n => n.Length > 0).ToList();
        var exts = scope.Exts.Select(e => e.ToLowerInvariant()).ToHashSet();
        bool folderMode = scope.Mode == ScopeMode.Folder;
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var found = new System.Collections.Concurrent.ConcurrentBag<string>();
        var stack = new System.Collections.Concurrent.ConcurrentQueue<string>();
        foreach (var r in scope.Roots.Select(r => r.Trim().Trim('"')).Where(Directory.Exists)) stack.Enqueue(r);

        // BFS song song theo từng "đợt" thư mục
        while (!stack.IsEmpty && !ct.IsCancellationRequested)
        {
            var level = new List<string>();
            while (stack.TryDequeue(out var d)) level.Add(d);
            Parallel.ForEach(level, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads), CancellationToken = ct }, dir =>
            {
                try
                {
                    bool takeHere = folderMode && names.Any(n => Path.GetFileName(dir).Contains(n, StringComparison.OrdinalIgnoreCase));
                    foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                    {
                        if (e is DirectoryInfo di)
                        {
                            if ((di.Attributes & FileAttributes.ReparsePoint) == 0) stack.Enqueue(di.FullName);
                            continue;
                        }
                        var fi = (FileInfo)e;
                        if (folderMode) { if (!takeHere) continue; }
                        else if (names.Count > 0 && !names.Any(n => fi.Name.Contains(n, StringComparison.OrdinalIgnoreCase))) continue;
                        if (exts.Count > 0 && !exts.Contains(fi.Extension.ToLowerInvariant())) continue;
                        if (!scope.Date.Match(fi)) continue;
                        if (seen.TryAdd(fi.FullName, 0)) { found.Add(fi.FullName); onFound?.Invoke(seen.Count); }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            });
        }
        return found.ToList();
    }
}

public sealed record Hit(string[] Keys, string File, string Sheet, int Row, string Line, string[] Cells);

public sealed class QueryStats
{
    private int _filesDone, _filesHit;
    private readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew();
    public int FilesTotal { get; internal set; }
    public int FilesDone => _filesDone;
    public int FilesHit => _filesHit;
    public int Rows { get; internal set; }
    public bool Truncated { get; internal set; }
    public bool Cancelled { get; internal set; }
    public string Phase { get; internal set; } = "";
    public List<string> Errors { get; } = new();
    public TimeSpan Elapsed => _sw.Elapsed;
    internal void FileDone(bool hit) { Interlocked.Increment(ref _filesDone); if (hit) Interlocked.Increment(ref _filesHit); }
    internal void Stop() => _sw.Stop();
}

/// <summary>Tìm ID trong nội dung file CSV/TXT/Excel. Dòng nào có dữ liệu cần tìm thì lấy NGUYÊN DÒNG đó.</summary>
public sealed class LogQueryEngine
{
    public const int MaxRows = 200_000;
    private const long BigFile = 64L * 1024 * 1024;
    private static readonly char[] CellSeps = { ',', ';', '\t', '|' };
    private static readonly char[] Quotes = { ' ', '\t', '"', '\'' };

    public QueryStats Stats { get; private set; } = new();
    public List<Hit> Results { get; private set; } = new();
    public List<string> NotFound { get; private set; } = new();
    public bool Running { get; private set; }

    // trạng thái của 1 lần chạy
    private sealed class Ctx
    {
        public HashSet<string> Keys = new();
        public AhoCorasick Aho = null!;
        public MatchMode Mode;
        public string Column = "";
    }

    public Task<QueryStats> RunAsync(FileScope scope, IEnumerable<string> keys, MatchMode mode = MatchMode.Exact,
        string column = "", int workers = 0, CancellationToken ct = default) =>
        Task.Run(() => Run(scope, keys, mode, column, workers, ct), ct);

    public QueryStats Run(FileScope scope, IEnumerable<string> keys, MatchMode mode, string column, int workers, CancellationToken ct)
    {
        var st = Stats = new QueryStats();
        Results = new(); NotFound = new(); Running = true;
        var orig = new Dictionary<string, string>();
        foreach (var k in keys.Select(k => k.Trim()).Where(k => k.Length > 0)) orig.TryAdd(k.ToLowerInvariant(), k);
        var found = new HashSet<string>();
        try
        {
            st.Phase = "Đang tìm file / 查找文件";
            var files = FileFinder.Find(scope, ct, n => st.FilesTotal = n);
            st.FilesTotal = files.Count;
            st.Phase = "Đang đọc file / 读取文件";
            if (files.Count == 0 || orig.Count == 0) return st;
            var ctx = new Ctx { Keys = orig.Keys.ToHashSet(), Aho = new AhoCorasick(orig.Keys), Mode = mode, Column = column.Trim() };
            var lk = new object();
            int dop = workers > 0 ? workers : Math.Min(8, Environment.ProcessorCount);
            try
            {
                Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = dop, CancellationToken = ct }, f =>
                {
                    List<Hit> hits;
                    try { hits = SearchFile(f, ctx); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        lock (lk) st.Errors.Add($"{f}: {ex.GetType().Name}: {ex.Message}");
                        st.FileDone(false);
                        return;
                    }
                    lock (lk)
                    {
                        foreach (var h in hits)
                        {
                            if (Results.Count >= MaxRows) { st.Truncated = true; break; }
                            Results.Add(h);
                            foreach (var k in h.Keys) found.Add(k);
                        }
                        st.Rows = Results.Count;
                    }
                    st.FileDone(hits.Count > 0);
                });
            }
            catch (OperationCanceledException) { st.Cancelled = true; }
        }
        finally
        {
            NotFound = orig.Where(kv => !found.Contains(kv.Key)).Select(kv => kv.Value).ToList();
            Results = Results.OrderBy(h => h.File, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Sheet).ThenBy(h => h.Row).ToList();
            st.Cancelled |= ct.IsCancellationRequested;
            st.Phase = st.Cancelled ? "Đã hủy / 已取消" : "Xong / 完成";
            st.Stop(); Running = false;
        }
        return st;
    }

    // ------------------------------------------------------------ đọc từng file
    private List<Hit> SearchFile(string path, Ctx c)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".xlsx" or ".xlsm" or ".xls" ? SearchExcel(path, c) : SearchText(path, c);
    }

    private List<Hit> SearchText(string path, Ctx c)
    {
        if (new FileInfo(path).Length > BigFile)
        {
            using var sr = new StreamReader(path, Encoding.UTF8, true);
            return ScanLines(ReadLines(sr), path, "", c);
        }
        var text = TextFile.Decode(File.ReadAllBytes(path));
        if (!c.Aho.Any(text.ToLowerInvariant())) return new(); // loại nhanh: file không chứa ID nào
        return ScanLines(text.Split('\n').Select(l => l.TrimEnd('\r')), path, "", c);
    }

    private static IEnumerable<string> ReadLines(StreamReader sr)
    {
        string? l;
        while ((l = sr.ReadLine()) != null) yield return l;
    }

    private List<Hit> ScanLines(IEnumerable<string> lines, string path, string sheet, Ctx c)
    {
        var res = new List<Hit>();
        int colIdx = -2; // -2 = chưa xác định, -1 = không có cột này trong file
        int n = 0;
        foreach (var line in lines)
        {
            n++;
            if (n == 1)
            {
                colIdx = ColIndex(line, c);
                if (colIdx == -1) break;
            }
            if (line.Trim().Length == 0) continue;
            var keys = MatchLine(line, colIdx < 0 ? null : colIdx, c);
            if (keys.Count > 0) res.Add(new Hit(keys.ToArray(), path, sheet, n, line, DisplayCells(line)));
        }
        return res;
    }

    private static string[] NormCells(string line) =>
        line.Split(CellSeps).Select(x => x.Trim(Quotes).ToLowerInvariant()).ToArray();

    /// <summary>null = mọi cột; -1 = file này không có cột đó.</summary>
    private static int ColIndex(string headerLine, Ctx c)
    {
        if (c.Column.Length == 0) return -2;
        var names = NormCells(headerLine);
        int i = Array.IndexOf(names, c.Column.ToLowerInvariant());
        if (i >= 0) return i;
        return int.TryParse(c.Column, out var num) && num > 0 ? num - 1 : -1;
    }

    private static List<string> MatchLine(string line, int? col, Ctx c)
    {
        var hit = c.Aho.Find(line.ToLowerInvariant());
        if (hit.Count == 0) return new();
        if (c.Mode == MatchMode.Exact)
        {
            var cells = NormCells(line);
            var pool = col == null ? cells.ToHashSet() : (col < cells.Length ? new HashSet<string> { cells[col.Value] } : new());
            return hit.Where(pool.Contains).ToList();
        }
        if (col == null) return hit.ToList();
        var cs = NormCells(line);
        var cell = col < cs.Length ? cs[col.Value] : "";
        return hit.Where(k => cell.Contains(k)).ToList();
    }

    /// <summary>Tách cột để hiển thị: dấu phân cách xuất hiện nhiều nhất, tôn trọng dấu nháy.</summary>
    internal static string[] DisplayCells(string line)
    {
        char d = CellSeps.OrderByDescending(ch => line.Count(x => x == ch)).First();
        if (!line.Contains(d)) return new[] { line.Trim() };
        var res = new List<string>(); var sb = new StringBuilder(); bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (q) { if (ch == '"') { if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else q = false; } else sb.Append(ch); }
            else if (ch == '"' && sb.ToString().Trim().Length == 0) { q = true; sb.Clear(); }
            else if (ch == d) { res.Add(sb.ToString().Trim()); sb.Clear(); }
            else sb.Append(ch);
        }
        res.Add(sb.ToString().Trim());
        return res.ToArray();
    }

    private List<Hit> SearchExcel(string path, Ctx c)
    {
        var res = new List<Hit>();
        foreach (var (sheet, rows) in ExcelReader.ReadAll(path))
        {
            if (rows.Count == 0) continue;
            int col = -2;
            if (c.Column.Length > 0)
            {
                var names = rows[0].Select(x => x.Trim().ToLowerInvariant()).ToList();
                int i = names.IndexOf(c.Column.ToLowerInvariant());
                col = i >= 0 ? i : (int.TryParse(c.Column, out var num) && num > 0 ? num - 1 : -1);
                if (col == -1) continue;
            }
            for (int r = 0; r < rows.Count; r++)
            {
                var cells = rows[r];
                if (cells.All(x => x.Length == 0)) continue;
                var low = cells.Select(x => x.Trim().ToLowerInvariant()).ToArray();
                List<string> keys;
                if (c.Mode == MatchMode.Exact)
                {
                    var pool = col < 0 ? low.ToHashSet() : (col < low.Length ? new HashSet<string> { low[col] } : new());
                    keys = c.Keys.Where(pool.Contains).ToList();
                }
                else
                {
                    var text = col < 0 ? string.Join("\u001f", low) : (col < low.Length ? low[col] : "");
                    keys = c.Aho.Find(text).ToList();
                }
                if (keys.Count > 0) res.Add(new Hit(keys.ToArray(), path, sheet, r + 1, string.Join(" | ", cells).TrimEnd(' ', '|'), cells.ToArray()));
            }
        }
        return res;
    }

    // ------------------------------------------------------------ xuất kết quả
    /// <summary>meta=false: chỉ dữ liệu đúng như file gốc. meta=true: thêm File/Sheet/Dòng + sheet NotFound.</summary>
    public void ExportXlsx(string path, bool meta = false)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Result");
        int r = 1;
        int maxCols = Results.Count == 0 ? 0 : Results.Max(h => h.Cells.Length);
        if (meta)
        {
            var head = new[] { "Key", "File", "Sheet", "Row", "Line" }.Concat(Enumerable.Range(1, maxCols).Select(i => $"Col{i}")).ToArray();
            for (int i = 0; i < head.Length; i++) ws.Cell(r, i + 1).Value = head[i];
            r++;
        }
        foreach (var h in Results)
        {
            int c = 1;
            if (meta)
            {
                ws.Cell(r, c++).Value = string.Join(", ", h.Keys);
                ws.Cell(r, c++).Value = h.File; ws.Cell(r, c++).Value = h.Sheet;
                ws.Cell(r, c++).Value = h.Row; ws.Cell(r, c++).Value = h.Line;
            }
            foreach (var cell in h.Cells) ws.Cell(r, c++).Value = cell;
            r++;
        }
        if (meta && NotFound.Count > 0)
        {
            var w2 = wb.AddWorksheet("NotFound");
            w2.Cell(1, 1).Value = "SN không thấy / 未找到";
            for (int i = 0; i < NotFound.Count; i++) w2.Cell(i + 2, 1).Value = NotFound[i];
        }
        wb.SaveAs(path);
    }

    public void ExportCsv(string path, bool meta = false)
    {
        using var w = new StreamWriter(path, false, new UTF8Encoding(true)) { NewLine = "\r\n" };
        if (meta) w.WriteLine("Key,File,Sheet,Row,Line");
        foreach (var h in Results)
        {
            if (meta) w.WriteLine(string.Join(",", Csv.Quote(string.Join(", ", h.Keys)), Csv.Quote(h.File), Csv.Quote(h.Sheet), h.Row, Csv.Quote(h.Line)));
            else if (h.Sheet.Length > 0) w.WriteLine(string.Join(",", h.Cells.Select(Csv.Quote)));
            else w.WriteLine(h.Line);   // nguyên văn dòng trong file gốc
        }
    }
}
