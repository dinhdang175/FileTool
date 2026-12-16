using System.ComponentModel;
using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.XamlIl.Runtime;

namespace FileTool.App;

/// <summary>Đa ngôn ngữ vi / en / zh. Thêm chuỗi mới: thêm 1 dòng vào bảng T bên dưới.</summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    private int _lang;   // 0 = vi, 1 = en, 2 = zh
    public static readonly string[] LanguageNames = { "Tiếng Việt", "English", "中文" };
    public static readonly string[] LanguageCodes = { "vi", "en", "zh" };

    public int Language
    {
        get => _lang;
        set { if (_lang == value) return; _lang = value; { PropertyChanged?.Invoke(this, new("Item[]")); PropertyChanged?.Invoke(this, new(string.Empty)); } }
    }

    public string this[string key] => T.TryGetValue(key, out var v) ? v[_lang] : key;
    public static string Get(string key) => Instance[key];
    public static string Format(string key, params object[] args) => string.Format(Instance[key], args);

    private static readonly Dictionary<string, string[]> T = new()
    {
        // key                 vi                                en                                  zh
        ["app_title"]       = new[] { "FileTool", "FileTool", "FileTool" },
        ["tab_transfer"]    = new[] { "Tìm & Copy/Move", "Find & Copy/Move", "查找与复制/移动" },
        ["tab_logquery"]    = new[] { "LogQuery (tra SN trong log)", "LogQuery (search logs)", "日志查询" },
        ["step1"]           = new[] { "BƯỚC 1", "STEP 1", "步骤 1" },
        ["step2"]           = new[] { "BƯỚC 2", "STEP 2", "步骤 2" },
        ["step3"]           = new[] { "BƯỚC 3", "STEP 3", "步骤 3" },
        ["src_folders"]     = new[] { "Thư mục nguồn (mỗi dòng 1 thư mục)", "Source folders (one per line)", "源文件夹(每行一个)" },
        ["add_folder"]      = new[] { "Thêm thư mục...", "Add folder...", "添加文件夹..." },
        ["conditions"]      = new[] { "Điều kiện", "Conditions", "条件" },
        ["find"]            = new[] { "Tìm", "Find", "查找" },
        ["t_file"]          = new[] { "File", "Files", "文件" },
        ["t_folder"]        = new[] { "Folder", "Folders", "文件夹" },
        ["t_both"]          = new[] { "Cả hai (folder trước, file sau)", "Both (folders first, then files)", "两者(先文件夹后文件)" },
        ["match_name"]      = new[] { "Khớp tên", "Name match", "名称匹配" },
        ["m_exact"]         = new[] { "Chính xác", "Exact", "完全匹配" },
        ["m_contains"]      = new[] { "Chứa", "Contains", "包含" },
        ["m_wildcard"]      = new[] { "Wildcard * ?", "Wildcard * ?", "通配符 * ?" },
        ["m_id"]            = new[] { "Theo ID", "By ID", "按ID" },
        ["prefix"]          = new[] { "Prefix", "Prefix", "前缀" },
        ["id_length"]       = new[] { "Độ dài ID (tính cả prefix)", "ID length (incl. prefix)", "ID长度(含前缀)" },
        ["names_list"]      = new[] { "Danh sách tên / ID (mỗi dòng 1 giá trị, để trống = mọi file)", "Names / IDs (one per line, empty = everything)", "名称 / ID 列表(每行一个,留空=全部)" },
        ["load_file"]       = new[] { "Nạp từ file...", "Load from file...", "从文件导入..." },
        ["lines"]           = new[] { "{0} dòng", "{0} lines", "{0} 行" },
        ["by_date"]         = new[] { "Theo ngày", "By date", "按日期" },
        ["d_modified"]      = new[] { "Ngày sửa", "Modified", "修改日期" },
        ["d_created"]       = new[] { "Ngày tạo", "Created", "创建日期" },
        ["from"]            = new[] { "Từ ngày", "From", "从" },
        ["to"]              = new[] { "Đến ngày", "To", "到" },
        ["dest_folder"]     = new[] { "Thư mục đích", "Destination folder", "目标文件夹" },
        ["browse"]          = new[] { "Chọn...", "Browse...", "浏览..." },
        ["action"]          = new[] { "Thao tác", "Action", "操作" },
        ["a_copy"]          = new[] { "Copy", "Copy", "复制" },
        ["a_move"]          = new[] { "Move", "Move", "移动" },
        ["a_list"]          = new[] { "Chỉ liệt kê", "List only", "仅列出" },
        ["duplicate"]       = new[] { "Trùng tên", "On duplicate", "重名处理" },
        ["dup_skip"]        = new[] { "Bỏ qua", "Skip", "跳过" },
        ["dup_over"]        = new[] { "Ghi đè", "Overwrite", "覆盖" },
        ["dup_rename"]      = new[] { "Đổi tên (1)", "Rename (1)", "重命名(1)" },
        ["keep_tree"]       = new[] { "Giữ cấu trúc thư mục", "Keep folder structure", "保留目录结构" },
        ["recursive"]       = new[] { "Quét cả thư mục con", "Include subfolders", "包含子目录" },
        ["run"]             = new[] { "Chạy", "Run", "开始" },
        ["stop"]            = new[] { "Dừng", "Stop", "停止" },
        ["ready"]           = new[] { "Sẵn sàng", "Ready", "就绪" },
        ["running"]         = new[] { "Đang chạy", "Running", "运行中" },
        ["done"]            = new[] { "Xong", "Done", "完成" },
        ["done_errors"]     = new[] { "Xong, có {0} lỗi", "Done with {0} errors", "完成,有 {0} 个错误" },
        ["cancelled"]       = new[] { "Đã dừng", "Stopped", "已停止" },
        ["m_scanned"]       = new[] { "ĐÃ QUÉT", "SCANNED", "已扫描" },
        ["m_matched"]       = new[] { "KHỚP", "MATCHED", "匹配" },
        ["m_done"]          = new[] { "XONG", "DONE", "完成" },
        ["m_skipped"]       = new[] { "BỎ QUA", "SKIPPED", "跳过" },
        ["m_errors"]        = new[] { "LỖI", "ERRORS", "错误" },
        ["m_speed"]         = new[] { "FILE/GIÂY", "FILES/SEC", "文件/秒" },
        ["open_logs"]       = new[] { "Mở thư mục nhật ký", "Open log folder", "打开日志文件夹" },
        ["log_hint"]        = new[] { "Mọi thao tác được ghi vào nhật ký CSV (nguồn → đích) để tra lại hoặc hoàn tác Move.", "Every operation is written to a CSV log (source → destination) so you can review or undo a Move.", "所有操作都会写入CSV日志(源→目标),便于查看或撤销移动。" },
        ["confirm_move_t"]  = new[] { "Xác nhận Move", "Confirm Move", "确认移动" },
        ["confirm_move"]    = new[] { "File sẽ bị chuyển khỏi thư mục nguồn ngay khi quét thấy. Có thể hoàn tác dựa vào nhật ký CSV.\nĐích: {0}", "Files are moved out of the source as soon as they are found. You can undo using the CSV log.\nDestination: {0}", "找到的文件会立即从源文件夹移走,可根据CSV日志撤销。\n目标:{0}" },
        ["ok"]              = new[] { "Đồng ý", "OK", "确定" },
        ["cancel"]          = new[] { "Hủy", "Cancel", "取消" },
        ["err_no_src"]      = new[] { "Chưa nhập thư mục nguồn", "Enter at least one source folder", "请输入源文件夹" },
        ["err_no_dest"]     = new[] { "Chưa nhập thư mục đích", "Enter a destination folder", "请输入目标文件夹" },
        ["err_id_cfg"]      = new[] { "Chế độ ID cần Prefix và Độ dài", "ID mode needs a prefix and a length", "ID模式需要前缀和长度" },
        ["err_no_cond"]     = new[] { "Cần ít nhất 1 điều kiện: danh sách tên hoặc khoảng ngày", "Add at least one condition: a name list or a date range", "至少需要一个条件:名称列表或日期范围" },
        // LogQuery
        ["lq_roots"]        = new[] { "Thư mục gốc (mỗi dòng 1 thư mục, quét lần lượt hết)", "Root folders (one per line, all are scanned)", "根目录(每行一个,依次全部扫描)" },
        ["lq_by"]           = new[] { "Tìm theo", "Search by", "查找方式" },
        ["lq_folder"]       = new[] { "Folder (đọc file ngay trong folder)", "Folder (read files directly inside)", "文件夹(读取其中的文件)" },
        ["lq_file"]         = new[] { "File", "File", "文件" },
        ["lq_names_folder"] = new[] { "Tên folder CHỨA (mỗi dòng 1 chuỗi)", "Folder name CONTAINS (one per line)", "文件夹名称包含(每行一个)" },
        ["lq_names_file"]   = new[] { "Tên file CHỨA (mỗi dòng 1 chuỗi, trống = mọi file)", "File name CONTAINS (one per line, empty = all files)", "文件名包含(每行一个,留空=所有文件)" },
        ["lq_hint_folder"]  = new[] { "Folder nào có tên chứa 1 trong các chuỗi trên → đọc TẤT CẢ file nằm ngay trong folder đó.", "Every folder whose name contains one of the strings → read ALL files directly inside it.", "名称包含上述任一字符串的文件夹 → 读取其中的所有文件。" },
        ["lq_hint_file"]    = new[] { "Quét tất cả file trong các thư mục gốc; có điền tên thì chỉ lấy file có tên chứa chuỗi đó.", "Scan every file under the roots; if names are given, only files whose name contains one of them.", "扫描根目录下所有文件;填写名称时只取文件名包含该字符串的文件。" },
        ["lq_exts"]         = new[] { "Đuôi file", "Extensions", "扩展名" },
        ["lq_date"]         = new[] { "File sinh ra từ ngày... đến ngày...", "Files created/modified between...", "文件生成日期范围..." },
        ["lq_keys"]         = new[] { "SN / ID cần tìm (mỗi dòng 1 giá trị)", "SN / IDs to find (one per line)", "要查找的 SN / ID(每行一个)" },
        ["lq_match"]        = new[] { "Khớp", "Match", "匹配" },
        ["lq_cell"]         = new[] { "Nguyên ô", "Whole cell", "整个单元格" },
        ["lq_contains"]     = new[] { "Chứa", "Contains", "包含" },
        ["lq_column"]       = new[] { "Chỉ cột (tên hoặc số, trống = mọi cột)", "Only column (name or number, empty = all)", "仅限列(名称或序号,留空=所有列)" },
        ["lq_search"]       = new[] { "Tìm", "Search", "查找" },
        ["lq_export_xlsx"]  = new[] { "Xuất Excel", "Export Excel", "导出Excel" },
        ["lq_export_csv"]   = new[] { "Xuất CSV", "Export CSV", "导出CSV" },
        ["lq_meta"]         = new[] { "Kèm File / Dòng / SN không thấy", "Include File / Row / not-found IDs", "包含文件/行号/未找到的ID" },
        ["lq_files"]        = new[] { "{0}/{1} file · {2} file có kết quả · {3} dòng · {4}", "{0}/{1} files · {2} with hits · {3} rows · {4}", "{0}/{1} 个文件 · {2} 个有结果 · {3} 行 · {4}" },
        ["lq_none"]         = new[] { "Không có file nào khớp phạm vi (tên, đuôi, ngày)", "No file matches the scope (names, extensions, dates)", "没有符合范围的文件(名称、扩展名、日期)" },
        ["lq_notfound"]     = new[] { "Không thấy {0}/{1} SN: {2}", "Not found {0}/{1}: {2}", "未找到 {0}/{1}: {2}" },
        ["lq_all"]          = new[] { "Tìm thấy đủ tất cả SN", "All IDs found", "全部找到" },
        ["lq_limit"]        = new[] { "Bảng chỉ hiện {0} dòng đầu, file xuất có đủ {1} dòng.", "The table shows the first {0} rows; the export has all {1}.", "表格仅显示前 {0} 行,导出文件包含全部 {1} 行。" },
        ["err_no_roots"]    = new[] { "Chưa nhập thư mục gốc", "Enter at least one root folder", "请输入根目录" },
        ["err_no_keys"]     = new[] { "Chưa nhập SN / ID", "Enter at least one SN / ID", "请输入 SN / ID" },
        ["err_no_fname"]    = new[] { "Tìm theo Folder cần ít nhất 1 tên folder chứa", "Folder search needs at least one folder name", "按文件夹查找至少需要一个文件夹名称" },
        ["no_results"]      = new[] { "Chưa có kết quả", "No results yet", "暂无结果" },
        ["saved"]           = new[] { "Đã lưu: {0}", "Saved: {0}", "已保存:{0}" },
        ["language"]        = new[] { "Ngôn ngữ", "Language", "语言" },
        ["about"]           = new[] { "Mã nguồn mở MIT · github.com/dinhdang175/FileTool", "Open source, MIT · github.com/dinhdang175/FileTool", "MIT开源 · github.com/dinhdang175/FileTool" },
    };
}

/// <summary>Dùng trong XAML: Text="{l:T key}". Tự cập nhật khi đổi ngôn ngữ.</summary>
public sealed class TExtension : MarkupExtension
{
    private static readonly List<(WeakReference<AvaloniaObject> Target, AvaloniaProperty Prop, string Key)> Registry = new();

    static TExtension() => Loc.Instance.PropertyChanged += (_, _) => Refresh();

    public TExtension(string key) => Key = key;
    public string Key { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget t
            && t.TargetObject is AvaloniaObject obj && t.TargetProperty is AvaloniaProperty prop)
            lock (Registry) Registry.Add((new WeakReference<AvaloniaObject>(obj), prop, Key));
        return Loc.Instance[Key];
    }

    private static void Refresh()
    {
        lock (Registry)
        {
            Registry.RemoveAll(r => !r.Target.TryGetTarget(out _));
            foreach (var (target, prop, key) in Registry)
                if (target.TryGetTarget(out var o)) o.SetValue(prop, Loc.Instance[key]);
        }
    }
}
