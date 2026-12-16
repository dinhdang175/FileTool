using ClosedXML.Excel;
using FileTool.Core;
using Xunit;

namespace FileTool.Tests;

public class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ft_" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string P(params string[] parts) => System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());
    public string Write(string rel, string content) { var f = P(rel); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(f)!); File.WriteAllText(f, content); return f; }
    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}

public class IdUtilsTests
{
    [Fact] public void ExtractId_cuts_by_prefix_and_length() => Assert.Equal("ab-12345", IdUtils.ExtractId("xx_ab-12345_log", "AB-", 8));
    [Fact] public void ExtractId_too_short_is_null() => Assert.Null(IdUtils.ExtractId("AB-12", "AB-", 8));
    [Fact] public void ExtractIds_dedupes_case_insensitive_keeps_order() =>
        Assert.Equal(new[] { "A1", "b2" }, IdUtils.ExtractIds(new[] { " A1 ", "a1", "b2", "" }));
    [Fact] public void SplitLines_handles_mixed_separators() => Assert.Equal(new[] { "a", "b", "c", "d" }, IdUtils.SplitLines("a\r\nb,c;d\n"));
}

public class MatcherTests
{
    [Fact] public void Exact_with_or_without_extension()
    {
        var m = new NameMatcher(NameMode.Exact, new[] { "abc", "xyz.csv" });
        Assert.True(m.Match("ABC.txt")); Assert.True(m.Match("xyz.csv")); Assert.True(m.Match("xyz.txt")); Assert.False(m.Match("abcd.txt"));
    }
    [Fact] public void Contains_many_keywords()
    {
        var m = new NameMatcher(NameMode.Contains, Enumerable.Range(0, 5000).Select(i => $"key{i:D5}"));
        Assert.True(m.Match("x_KEY04999_y.csv")); Assert.False(m.Match("key9999x.csv"));
    }
    [Fact] public void Wildcard() { var m = new NameMatcher(NameMode.Wildcard, new[] { "*_NG_*.jpg" }); Assert.True(m.Match("a_ng_1.JPG")); Assert.False(m.Match("a_ok_1.jpg")); }
    [Fact] public void Id_mode_dir_uses_whole_name()
    {
        var m = new NameMatcher(NameMode.Id, new[] { "AB-0001" }, "AB-", 7);
        Assert.True(m.Match("AB-0001", true)); Assert.True(m.Match("x_ab-0001_y.csv")); Assert.False(m.Match("AB-0002.csv"));
    }
    [Fact] public void Empty_list_matches_all() => Assert.True(new NameMatcher(NameMode.Exact, Array.Empty<string>()).Match("anything"));
}

public class TransferTests
{
    private static TransferJob Job(TempDir t, NameMatcher m, TargetKind k = TargetKind.File, TransferAction a = TransferAction.Copy,
        DateFilter? d = null, DuplicatePolicy dup = DuplicatePolicy.Skip, params string[] src) => new()
    {
        Sources = src.Length > 0 ? src.ToList() : new() { t.P("src") }, Destination = t.P("out"), Matcher = m, Target = k, Action = a,
        Date = d ?? new DateFilter(), OnDuplicate = dup, LogDir = t.P("logs")
    };

    [Fact] public async Task Copy_by_exact_name_keeps_tree()
    {
        using var t = new TempDir();
        t.Write("src/a/x1.csv", "1"); t.Write("src/b/x2.csv", "2"); t.Write("src/b/y.csv", "3");
        var st = await new TransferEngine().RunAsync(Job(t, new NameMatcher(NameMode.Exact, new[] { "x1", "x2" })));
        Assert.Equal(2, st.Done); Assert.Equal(3, st.ScannedFiles);
        Assert.True(File.Exists(t.P("out", "a", "x1.csv"))); Assert.True(File.Exists(t.P("out", "b", "x2.csv"))); Assert.False(File.Exists(t.P("out", "b", "y.csv")));
        Assert.True(File.Exists(st.LogPath));
    }
    [Fact] public async Task Duplicate_policies()
    {
        using var t = new TempDir();
        t.Write("src/x.csv", "new"); t.Write("out/x.csv", "old");
        var m = new NameMatcher(NameMode.Exact, new[] { "x" });
        var e = new TransferEngine();
        var s1 = await e.RunAsync(Job(t, m)); Assert.Equal(1, s1.Skipped); Assert.Equal("old", File.ReadAllText(t.P("out", "x.csv")));
        await e.RunAsync(Job(t, m, dup: DuplicatePolicy.Rename)); Assert.Equal("new", File.ReadAllText(t.P("out", "x(1).csv")));
        await e.RunAsync(Job(t, m, dup: DuplicatePolicy.Overwrite)); Assert.Equal("new", File.ReadAllText(t.P("out", "x.csv")));
    }
    [Fact] public async Task Move_removes_source()
    {
        using var t = new TempDir();
        var f = t.Write("src/x.csv", "1");
        await new TransferEngine().RunAsync(Job(t, new NameMatcher(NameMode.Exact, new[] { "x" }), a: TransferAction.Move));
        Assert.False(File.Exists(f)); Assert.True(File.Exists(t.P("out", "x.csv")));
    }
    [Fact] public async Task List_does_not_touch_files()
    {
        using var t = new TempDir(); t.Write("src/x.csv", "1");
        var st = await new TransferEngine().RunAsync(Job(t, new NameMatcher(NameMode.Exact, new[] { "x" }), a: TransferAction.List));
        Assert.Equal(1, st.Done); Assert.False(Directory.Exists(t.P("out")));
    }
    [Fact] public async Task Both_runs_folders_before_files_and_does_not_descend_into_matched_folder()
    {
        using var t = new TempDir();
        t.Write("src/PASS_1/in.txt", "1"); t.Write("src/PASS_1/PASS_file.txt", "2"); t.Write("src/other/PASS_file2.txt", "3");
        var st = await new TransferEngine().RunAsync(Job(t, new NameMatcher(NameMode.Contains, new[] { "pass" }), TargetKind.Both));
        var rows = File.ReadAllLines(st.LogPath).Skip(1).Select(l => l.Split(',')[1]).ToList();
        Assert.Equal(new[] { "dir", "file" }, rows.Distinct().ToArray());         // dir trước, file sau
        Assert.Equal(1, rows.Count(r => r == "dir")); Assert.Equal(1, rows.Count(r => r == "file")); // PASS_file trong folder đã copy cả folder, không lặp
        Assert.True(File.Exists(t.P("out", "PASS_1", "in.txt"))); Assert.True(File.Exists(t.P("out", "other", "PASS_file2.txt")));
    }
    [Fact] public async Task Date_filter_by_modified()
    {
        using var t = new TempDir();
        var old = t.Write("src/old.csv", "1"); var recent = t.Write("src/new.csv", "2");
        File.SetLastWriteTime(old, DateTime.Now.AddDays(-30));
        var df = new DateFilter(DateField.Modified, DateTime.Now.AddDays(-5), DateTime.Now);
        var st = await new TransferEngine().RunAsync(Job(t, new NameMatcher(NameMode.Contains, Array.Empty<string>()), d: df));
        Assert.Equal(1, st.Done); Assert.True(File.Exists(t.P("out", "new.csv")));
    }
    [Fact] public async Task Destination_inside_source_is_not_scanned()
    {
        using var t = new TempDir(); t.Write("src/x.csv", "1");
        var job = new TransferJob { Sources = { t.P("src") }, Destination = t.P("src", "out"), Matcher = new NameMatcher(NameMode.Contains, new[] { "x" }), LogDir = t.P("logs") };
        var e = new TransferEngine(); await e.RunAsync(job); var st = await e.RunAsync(job);
        Assert.Equal(1, st.ScannedFiles);
    }
    [Fact] public async Task Missing_source_is_reported_not_thrown()
    {
        using var t = new TempDir();
        var st = await new TransferEngine().RunAsync(Job(t, new NameMatcher(NameMode.Exact, new[] { "x" }), src: t.P("nope")));
        Assert.Equal(1, st.Errors);
    }
}

public class LogQueryTests
{
    private static (TempDir, FileScope) Setup()
    {
        var t = new TempDir();
        t.Write("a.csv", "Station FCT report\nTime,SN,Result\n10:00,ABC123,PASS\n10:01, \"abc124\" ,FAIL\n10:02,XABC123X,PASS\n");
        t.Write("b.txt", "10:05;ABC123;note, with comma;OK\n10:06|ZZZ|ABC125|x\n\n2nd line ABC123,2\n");
        t.Write("c.csv", "SN,Result\nABC126,PASS\n");
        using (var wb = new XLWorkbook())
        {
            var ws = wb.AddWorksheet("S1"); ws.Cell(1, 1).Value = "SN"; ws.Cell(2, 1).Value = 123456; ws.Cell(3, 1).Value = "abc123"; ws.Cell(4, 1).Value = "xx abc123 yy";
            wb.SaveAs(t.P("d.xlsx"));
        }
        return (t, new FileScope { Roots = { t.Path }, Mode = ScopeMode.File });
    }

    [Fact] public void Exact_takes_whole_line_when_any_cell_equals_id()
    {
        var (t, sc) = Setup(); using var _ = t;
        var e = new LogQueryEngine(); var st = e.Run(sc, new[] { "ABC123", "ABC124", "123456" }, MatchMode.Exact, "", 0, default);
        Assert.Equal(5, e.Results.Count);
        Assert.Contains(e.Results, h => h.Line == "10:00,ABC123,PASS");
        Assert.Contains(e.Results, h => h.Line == "10:01, \"abc124\" ,FAIL");
        Assert.Contains(e.Results, h => h.Line == "10:05;ABC123;note, with comma;OK");
        Assert.DoesNotContain(e.Results, h => h.Line.Contains("XABC123X"));
        Assert.Empty(e.NotFound);
    }
    [Fact] public void Contains_matches_anywhere_in_line()
    {
        var (t, sc) = Setup(); using var _ = t;
        var e = new LogQueryEngine(); e.Run(sc, new[] { "ABC123" }, MatchMode.Contains, "", 0, default);
        Assert.Equal(6, e.Results.Count);
    }
    [Fact] public void Column_limit_by_name_and_number()
    {
        var (t, sc) = Setup(); using var _ = t;
        var e = new LogQueryEngine();
        e.Run(sc, new[] { "ABC123" }, MatchMode.Exact, "SN", 0, default); Assert.Single(e.Results);   // chỉ d.xlsx có cột SN ở dòng 1
        e.Run(sc, new[] { "ABC123", "ABC126" }, MatchMode.Exact, "2", 0, default); Assert.Equal(2, e.Results.Count);
    }
    [Fact] public void Folder_mode_reads_only_files_directly_in_matching_folder()
    {
        using var t = new TempDir();
        t.Write("run1/PASS_x/f.csv", "SN1,ok\n"); t.Write("run1/PASS_x/deep/g.csv", "SN1,deep\n"); t.Write("run1/other/h.csv", "SN1,no\n");
        var sc = new FileScope { Roots = { t.Path }, Mode = ScopeMode.Folder, Names = { "pass_x" } };
        var e = new LogQueryEngine(); e.Run(sc, new[] { "SN1" }, MatchMode.Exact, "", 0, default);
        Assert.Single(e.Results); Assert.EndsWith("f.csv", e.Results[0].File);
    }
    [Fact] public void Same_name_in_different_roots_both_read_but_same_path_once()
    {
        using var t = new TempDir();
        t.Write("A/s.csv", "SN1,fromA\n"); t.Write("B/s.csv", "SN1,fromB\n");
        var sc = new FileScope { Roots = { t.P("A"), t.P("B"), t.P("A") } };
        var e = new LogQueryEngine(); e.Run(sc, new[] { "SN1" }, MatchMode.Exact, "", 0, default);
        Assert.Equal(2, e.Results.Count);
    }
    [Fact] public void Export_as_source_and_with_meta()
    {
        var (t, sc) = Setup(); using var _ = t;
        var e = new LogQueryEngine(); e.Run(sc, new[] { "ABC124", "NOPE" }, MatchMode.Exact, "", 0, default);
        e.ExportCsv(t.P("o.csv")); Assert.Equal("10:01, \"abc124\" ,FAIL", File.ReadAllText(t.P("o.csv")).Trim('﻿').TrimEnd());
        e.ExportCsv(t.P("m.csv"), true); Assert.Contains("NOPE", string.Join("", e.NotFound));
        e.ExportXlsx(t.P("o.xlsx"), true);
        using var wb = new XLWorkbook(t.P("o.xlsx")); Assert.Equal("NOPE", wb.Worksheet("NotFound").Cell(2, 1).GetString());
    }
}
