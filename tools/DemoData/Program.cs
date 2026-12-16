// Tạo dữ liệu demo để thử FileTool: hàng trăm nghìn file, folder lồng nhau, nhiều loại đuôi, ngày khác nhau.
// Chạy:  dotnet run --project tools/DemoData -- <thư mục đích> [số file, mặc định 300000]
using ClosedXML.Excel;

var outDir = args.Length > 0 ? args[0] : "FileTool_Demo";
var total = args.Length > 1 && int.TryParse(args[1], out var n) ? n : 300_000;
if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
{ Console.WriteLine($"Thư mục '{outDir}' không trống, hãy chọn thư mục mới."); return 1; }
Directory.CreateDirectory(outDir);
outDir = Path.GetFullPath(outDir);

var rnd = new Random(2026);
string[] lines = { "LINE_A", "LINE_B", "LINE_C", "LINE_D" };
string[] stations = { "FCT", "ICT", "AOI", "PACK" };
var today = DateTime.Today;
long made = 0, folders = 0;
var knownSn = new List<string>();
var sw = System.Diagnostics.Stopwatch.StartNew();

// Cấu trúc: Production / LINE / Station_xxx_yyyy-MM-dd / Batch_nn / [Sub_n] / files
var dirs = new List<string>();
foreach (var line in lines)
    for (int day = 0; day < 30; day++)
    {
        var date = today.AddDays(-day);
        foreach (var st in stations)
            for (int b = 1; b <= 3; b++)
            {
                var d = Path.Combine(outDir, "Production", line, $"Station_{st}_{date:yyyy-MM-dd}", $"Batch_{b:00}");
                dirs.Add(d);
                if (rnd.Next(4) == 0) dirs.Add(Path.Combine(d, "Sub_1", "Retest"));  // thư mục con sâu hơn
            }
    }
foreach (var d in dirs) { Directory.CreateDirectory(d); folders++; }
Directory.CreateDirectory(Path.Combine(outDir, "Photos"));
Directory.CreateDirectory(Path.Combine(outDir, "Docs"));

string[] exts = { ".csv", ".csv", ".csv", ".txt", ".log", ".jpg", ".bin" };
int perDir = Math.Max(1, total / dirs.Count);
Parallel.For(0, dirs.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, di =>
{
    var r = new Random(di * 7919 + 1);
    var dir = dirs[di];
    var date = DateTime.ParseExact(Path.GetFileName(Path.GetDirectoryName(dir.Contains("Sub_1") ? Path.GetDirectoryName(Path.GetDirectoryName(dir))! : dir))!.Split('_')[2], "yyyy-MM-dd", null);
    for (int i = 0; i < perDir; i++)
    {
        var ext = exts[r.Next(exts.Length)];
        var sn = $"ABC{r.Next(100000, 999999)}-{di:D4}{i:D3}";
        var st = dir.Contains("_FCT_") ? "FCT" : dir.Contains("_ICT_") ? "ICT" : dir.Contains("_AOI_") ? "AOI" : "PACK";
        var name = $"{sn}_{st}{ext}";
        var path = Path.Combine(dir, name);
        if (ext == ".csv")
            File.WriteAllText(path, $"SN,Station,Result,Time,Value\n{sn},{st},{(r.Next(10) == 0 ? "FAIL" : "PASS")},{date:yyyy-MM-dd} {r.Next(24):00}:{r.Next(60):00}:{r.Next(60):00},{r.NextDouble() * 10:F3}\n");
        else if (ext == ".txt" || ext == ".log")
            File.WriteAllText(path, $"[{date:yyyy-MM-dd}] unit {sn} tested at {st}\nresult={(r.Next(10) == 0 ? "FAIL" : "PASS")}\n");
        else File.WriteAllBytes(path, new byte[64]);
        var t = date.AddHours(r.Next(24)).AddMinutes(r.Next(60));
        File.SetLastWriteTime(path, t); File.SetCreationTime(path, t);
        var c = Interlocked.Increment(ref made);
        if (ext == ".csv" && c % 997 == 0) lock (knownSn) knownSn.Add(sn);
    }
});

// vài file Excel (LogQuery đọc được .xlsx)
for (int i = 1; i <= 10; i++)
{
    using var wb = new XLWorkbook();
    var ws = wb.AddWorksheet("Data");
    ws.Cell(1, 1).Value = "SN"; ws.Cell(1, 2).Value = "Result"; ws.Cell(1, 3).Value = "Note";
    for (int row = 2; row <= 60; row++)
    {
        var sn = $"XLS{i:D2}-{row:D4}";
        ws.Cell(row, 1).Value = sn; ws.Cell(row, 2).Value = row % 9 == 0 ? "FAIL" : "PASS"; ws.Cell(row, 3).Value = "demo";
        if (row % 20 == 0) knownSn.Add(sn);
    }
    var p = Path.Combine(outDir, "Production", lines[i % lines.Length], $"Report_{i:00}.xlsx");
    wb.SaveAs(p); made++;
}
for (int i = 1; i <= 200; i++) { File.WriteAllBytes(Path.Combine(outDir, "Photos", $"IMG_{i:0000}.jpg"), new byte[64]); made++; }
for (int i = 1; i <= 50; i++) { File.WriteAllText(Path.Combine(outDir, "Docs", $"Manual_{i:00}.txt"), "demo"); made++; }

// danh sách thử: SN có thật + vài SN không có (để thấy mục "không tìm thấy")
var pick = knownSn.OrderBy(_ => rnd.Next()).Take(40).ToList();
pick.AddRange(new[] { "ZZZ000000-0000", "NOTFOUND-1", "NOTFOUND-2" });
File.WriteAllLines(Path.Combine(outDir, "demo_sn_list.txt"), pick);
File.WriteAllLines(Path.Combine(outDir, "demo_folder_names.txt"), new[] { "Station_FCT", "Station_ICT" });

Console.WriteLine($"Xong: {made:N0} file, {folders:N0} thư mục trong {sw.Elapsed.TotalSeconds:F1}s");
Console.WriteLine($"Thư mục demo: {outDir}");
Console.WriteLine($"Danh sách SN để thử LogQuery: {Path.Combine(outDir, "demo_sn_list.txt")}");
return 0;
