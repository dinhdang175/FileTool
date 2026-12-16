using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FileTool.Core;

namespace FileTool.App;

public partial class MainWindow : Window
{
    private readonly TransferEngine _tr = new();
    private CancellationTokenSource? _trCts;
    private readonly LogQueryEngine _lq = new();
    private CancellationTokenSource? _lqCts;
    private readonly ObservableCollection<RowVm> _rows = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private long _logSeq;
    private readonly StringBuilder _logBuf = new();
    private string[] _lqHeaders = Array.Empty<string>();

    public sealed record RowVm(string Keys, string File, string Row, string Line);

    public MainWindow()
    {
        Loc.Instance.Language = DetectLang();
        InitializeComponent();
        LangBox.ItemsSource = Loc.LanguageNames;
        LangBox.SelectedIndex = Loc.Instance.Language;
        LangBox.SelectionChanged += (_, _) => { Loc.Instance.Language = Math.Max(0, LangBox.SelectedIndex); FillCombos(); UpdateLqHint(); UpdateCounts(); };
        FillCombos();
        UpdateLqHint();
        BuildGrid();
        LqGrid.ItemsSource = _rows;
        TrDest.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "FileTool_Output");

        TrMode.SelectionChanged += (_, _) => TrIdPanel.IsVisible = TrMode.SelectedIndex == 3;
        TrNames.TextChanged += (_, _) => UpdateCounts();
        LqKeys.TextChanged += (_, _) => UpdateCounts();
        LqScope.SelectionChanged += (_, _) => UpdateLqHint();
        TrAddSrc.Click += async (_, _) => await AddFolder(TrSources);
        LqAddRoot.Click += async (_, _) => await AddFolder(LqRoots);
        TrBrowseDest.Click += async (_, _) => { var p = await PickFolder(); if (p != null) TrDest.Text = p; };
        TrLoadList.Click += async (_, _) => await LoadList(TrNames);
        LqLoadKeys.Click += async (_, _) => await LoadList(LqKeys);
        TrRun.Click += OnTransferRun;
        TrStop.Click += (_, _) => _trCts?.Cancel();
        LqRun.Click += OnQueryRun;
        LqStop.Click += (_, _) => _lqCts?.Cancel();
        LqXlsx.Click += async (_, _) => await Export(true);
        LqCsv.Click += async (_, _) => await Export(false);
        TrOpenLogs.Click += (_, _) => OpenFolder(Path.GetFullPath("logs"));
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        UpdateCounts();
    }

    private static int DetectLang() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
    { "vi" => 0, "zh" => 2, _ => 1 };

    // ---------- UI helpers ----------
    private void FillCombos()
    {
        void Fill(ComboBox c, params string[] keys)
        {
            var i = Math.Max(0, c.SelectedIndex);
            c.ItemsSource = keys.Select(Loc.Get).ToList();
            c.SelectedIndex = i;
        }
        Fill(TrTarget, "t_file", "t_folder", "t_both");
        Fill(TrMode, "m_contains", "m_exact", "m_wildcard", "m_id");
        Fill(TrDateField, "d_modified", "d_created");
        Fill(TrAction, "a_copy", "a_move", "a_list");
        Fill(TrDup, "dup_skip", "dup_over", "dup_rename");
        Fill(LqScope, "lq_file", "lq_folder");
        Fill(LqMatch, "lq_cell", "lq_contains");
        Fill(LqDateField, "d_modified", "d_created");
        if (_rows.Count == 0) LqStatus.Text = Loc.Get("no_results");
    }

    private void UpdateLqHint()
    {
        bool folder = LqScope.SelectedIndex == 1;
        LqNamesLabel.Text = Loc.Get(folder ? "lq_names_folder" : "lq_names_file");
        LqHint.Text = Loc.Get(folder ? "lq_hint_folder" : "lq_hint_file");
    }

    private void UpdateCounts()
    {
        TrNamesCount.Text = Loc.Format("lines", IdUtils.SplitLines(TrNames.Text).Count);
        LqKeysCount.Text = Loc.Format("lines", IdUtils.SplitLines(LqKeys.Text).Count);
    }

    private async Task<string?> PickFolder()
    {
        var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }

    private async Task AddFolder(TextBox box)
    {
        var p = await PickFolder();
        if (p == null) return;
        box.Text = string.IsNullOrWhiteSpace(box.Text) ? p : box.Text!.TrimEnd() + Environment.NewLine + p;
    }

    private async Task LoadList(TextBox box)
    {
        var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("txt / csv / xlsx") { Patterns = new[] { "*.txt", "*.csv", "*.xlsx", "*.xls" } } }
        });
        var path = r.Count > 0 ? r[0].TryGetLocalPath() : null;
        if (path == null) return;
        try { box.Text = string.Join(Environment.NewLine, IdUtils.ReadListFile(path)); }
        catch (Exception ex) { await Msg(ex.Message); }
    }

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            if (OperatingSystem.IsWindows()) Process.Start("explorer.exe", path);
            else if (OperatingSystem.IsMacOS()) Process.Start("open", path);
            else Process.Start("xdg-open", path);
        }
        catch { }
    }

    private async Task Msg(string text, string? title = null)
    {
        var ok = new Button { Content = Loc.Get("ok"), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, MinWidth = 80 };
        var dlg = new Window
        {
            Title = title ?? "FileTool", Width = 460, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
            Content = new StackPanel { Margin = new(18), Spacing = 14, Children = { new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, ok } }
        };
        ok.Click += (_, _) => dlg.Close();
        await dlg.ShowDialog(this);
    }

    private async Task<bool> Confirm(string title, string text)
    {
        bool res = false;
        var ok = new Button { Content = Loc.Get("ok"), MinWidth = 80 };
        var no = new Button { Content = Loc.Get("cancel"), MinWidth = 80 };
        var dlg = new Window
        {
            Title = title, Width = 480, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
            Content = new StackPanel
            {
                Margin = new(18), Spacing = 14,
                Children =
                {
                    new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, Children = { no, ok } }
                }
            }
        };
        ok.Click += (_, _) => { res = true; dlg.Close(); };
        no.Click += (_, _) => dlg.Close();
        await dlg.ShowDialog(this);
        return res;
    }

    private static DateTime? D(CalendarDatePicker p) => p.SelectedDate?.Date;

    // ---------- Transfer ----------
    private async void OnTransferRun(object? s, RoutedEventArgs e)
    {
        var srcs = IdUtils.SplitLines(TrSources.Text);
        var names = IdUtils.SplitLines(TrNames.Text);
        bool useDate = TrUseDate.IsChecked == true;
        var mode = (NameMode)Math.Max(0, TrMode.SelectedIndex);
        var action = (TransferAction)Math.Max(0, TrAction.SelectedIndex);
        if (srcs.Count == 0) { await Msg(Loc.Get("err_no_src")); return; }
        if (action != TransferAction.List && string.IsNullOrWhiteSpace(TrDest.Text)) { await Msg(Loc.Get("err_no_dest")); return; }
        if (mode == NameMode.Id && (string.IsNullOrEmpty(TrPrefix.Text) || (TrIdLen.Value ?? 0) <= 0)) { await Msg(Loc.Get("err_id_cfg")); return; }
        if (names.Count == 0 && !useDate) { await Msg(Loc.Get("err_no_cond")); return; }
        if (action == TransferAction.Move &&
            !await Confirm(Loc.Get("confirm_move_t"), Loc.Format("confirm_move", TrDest.Text ?? ""))) return;

        var job = new TransferJob
        {
            Sources = srcs,
            Destination = TrDest.Text ?? "",
            Matcher = new NameMatcher(mode, names, TrPrefix.Text, (int)(TrIdLen.Value ?? 0)),
            Date = useDate ? new DateFilter((DateField)Math.Max(0, TrDateField.SelectedIndex), D(TrFrom), D(TrTo)) : new DateFilter(),
            Target = (TargetKind)Math.Max(0, TrTarget.SelectedIndex),
            Action = action,
            OnDuplicate = (DuplicatePolicy)Math.Max(0, TrDup.SelectedIndex),
            KeepTree = TrKeepTree.IsChecked == true,
            Recursive = TrRecursive.IsChecked == true,
            LogDir = Path.GetFullPath("logs"),
        };
        _logSeq = 0; _logBuf.Clear(); TrLog.Text = "";
        _trCts = new CancellationTokenSource();
        TrRun.IsEnabled = false; TrStop.IsEnabled = true;
        TrStatus.Text = Loc.Get("running");
        try { await _tr.RunAsync(job, _trCts.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _logBuf.AppendLine("ERROR: " + ex.Message); }
        Tick();
        var st = _tr.Stats;
        TrStatus.Text = st.Cancelled ? Loc.Get("cancelled")
            : st.Errors > 0 ? Loc.Format("done_errors", st.Errors) : Loc.Get("done");
        TrRun.IsEnabled = true; TrStop.IsEnabled = false;
    }

    private void Tick()
    {
        var st = _tr.Stats;
        MScanned.Text = st.ScannedFiles.ToString("N0");
        MMatched.Text = st.Matched.ToString("N0");
        MDone.Text = st.Done.ToString("N0");
        MSkipped.Text = st.Skipped.ToString("N0");
        MErrors.Text = st.Errors.ToString("N0");
        var sec = Math.Max(0.001, st.Elapsed.TotalSeconds);
        MSpeed.Text = (st.ScannedFiles / sec).ToString("N0");
        if (_tr.Running && !string.IsNullOrEmpty(st.Phase)) TrStatus.Text = $"{Loc.Get("running")} · {st.Phase} · {st.Elapsed:hh\\:mm\\:ss}";
        var lines = _tr.RecentSince(_logSeq);
        if (lines.Count > 0)
        {
            _logSeq = lines[^1].Seq;
            foreach (var l in lines) _logBuf.AppendLine(l.Line);
            var t = _logBuf.ToString();
            if (t.Length > 60000) { t = t[^40000..]; _logBuf.Clear().Append(t); }
            TrLog.Text = t;
            TrLog.CaretIndex = t.Length;
            Dispatcher.UIThread.Post(() => TrLog.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()?.ScrollToEnd(), DispatcherPriority.Background);
        }
    }

    // ---------- LogQuery ----------
    private async void OnQueryRun(object? s, RoutedEventArgs e)
    {
        var roots = IdUtils.SplitLines(LqRoots.Text);
        var keys = IdUtils.SplitLines(LqKeys.Text);
        bool folder = LqScope.SelectedIndex == 1;
        var names = IdUtils.SplitLines(LqNames.Text);
        if (roots.Count == 0) { await Msg(Loc.Get("err_no_roots")); return; }
        if (keys.Count == 0) { await Msg(Loc.Get("err_no_keys")); return; }
        if (folder && names.Count == 0) { await Msg(Loc.Get("err_no_fname")); return; }
        var exts = (LqExts.Text ?? "").Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.StartsWith('.') ? x.ToLowerInvariant() : "." + x.ToLowerInvariant()).ToArray();
        var scope = new FileScope
        {
            Roots = roots, Mode = folder ? ScopeMode.Folder : ScopeMode.File, Names = names,
            Exts = exts.Length > 0 ? exts : new[] { ".csv", ".txt", ".xlsx", ".xls" },
            Date = LqUseDate.IsChecked == true ? new DateFilter((DateField)Math.Max(0, LqDateField.SelectedIndex), D(LqFrom), D(LqTo)) : new DateFilter(),
        };
        _lqCts = new CancellationTokenSource();
        LqRun.IsEnabled = false; LqStop.IsEnabled = true; LqXlsx.IsEnabled = LqCsv.IsEnabled = false;
        _rows.Clear();
        LqStatus.Text = Loc.Get("running");
        var prog = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        prog.Tick += (_, _) => LqStatus.Text = $"{Loc.Get("running")} · {_lq.Stats.Phase} {_lq.Stats.FilesDone}/{_lq.Stats.FilesTotal}";
        prog.Start();
        try
        {
            var mode = LqMatch.SelectedIndex == 1 ? MatchMode.Contains : MatchMode.Exact;
            await _lq.RunAsync(scope, keys, mode, LqColumn.Text ?? "", 0, _lqCts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await Msg(ex.Message); }
        prog.Stop();
        ShowResults(keys.Count);
        LqRun.IsEnabled = true; LqStop.IsEnabled = false;
    }

    private void BuildGrid()
    {
        LqGrid.Columns.Clear();
        void Col(string h, string path, double w = double.NaN) =>
            LqGrid.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Avalonia.Data.Binding(path), Width = double.IsNaN(w) ? DataGridLength.Auto : new DataGridLength(w) });
        Col("SN", nameof(RowVm.Keys), 150);
        Col("File", nameof(RowVm.File), 260);
        Col("#", nameof(RowVm.Row), 60);
        Col("Line", nameof(RowVm.Line), 700);
    }

    private void ShowResults(int keyCount)
    {
        var st = _lq.Stats;
        foreach (var h in _lq.Results.Take(5000))
            _rows.Add(new RowVm(string.Join(", ", h.Keys), Path.GetFileName(h.File) + (string.IsNullOrEmpty(h.Sheet) ? "" : " [" + h.Sheet + "]"), h.Row.ToString(), h.Line));
        if (st.FilesTotal == 0) { LqStatus.Text = Loc.Get("lq_none"); return; }
        var sb = new StringBuilder(Loc.Format("lq_files", st.FilesDone, st.FilesTotal, st.FilesHit, _lq.Results.Count, st.Elapsed.ToString("mm\\:ss\\.f")));
        sb.Append("  ·  ");
        var nf = _lq.NotFound;
        sb.Append(nf.Count == 0 ? Loc.Get("lq_all")
            : Loc.Format("lq_notfound", nf.Count, keyCount, string.Join(", ", nf.Take(8)) + (nf.Count > 8 ? " ..." : "")));
        if (_lq.Results.Count > 5000) sb.Append("  ·  ").Append(Loc.Format("lq_limit", 5000, _lq.Results.Count));
        if (st.Cancelled) sb.Append("  ·  ").Append(Loc.Get("cancelled"));
        LqStatus.Text = sb.ToString();
        LqXlsx.IsEnabled = LqCsv.IsEnabled = _lq.Results.Count > 0;
    }

    private async Task Export(bool xlsx)
    {
        var ext = xlsx ? "xlsx" : "csv";
        var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"logquery_{DateTime.Now:yyyyMMdd_HHmmss}.{ext}",
            DefaultExtension = ext,
            FileTypeChoices = new[] { new FilePickerFileType(ext.ToUpperInvariant()) { Patterns = new[] { "*." + ext } } }
        });
        var path = f?.TryGetLocalPath();
        if (path == null) return;
        try
        {
            bool meta = LqMeta.IsChecked == true;
            if (xlsx) _lq.ExportXlsx(path, meta); else _lq.ExportCsv(path, meta);
            await Msg(Loc.Format("saved", path));
        }
        catch (Exception ex) { await Msg(ex.Message); }
    }
}
