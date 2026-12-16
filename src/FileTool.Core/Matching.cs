using System.Text.RegularExpressions;

namespace FileTool.Core;

public enum NameMode { Exact, Contains, Wildcard, Id }

/// <summary>Khớp tên file/folder với danh sách. Danh sách rỗng = khớp tất cả.</summary>
public sealed class NameMatcher
{
    private readonly bool _matchAll;
    private readonly HashSet<string> _set = new();
    private readonly AhoCorasick? _aho;
    private readonly Regex? _re;
    private readonly string _prefix;
    private readonly int _length;
    public NameMode Mode { get; }
    public bool IsActive => !_matchAll;
    public string Prefix => _prefix;
    public int Length => _length;

    public NameMatcher(NameMode mode, IEnumerable<string> names, string? prefix = "", int length = 0)
    {
        Mode = mode; _prefix = prefix ?? ""; _length = length;
        var low = names.Select(n => n.Trim().ToLowerInvariant()).Where(n => n.Length > 0).Distinct().ToList();
        _matchAll = low.Count == 0;
        if (_matchAll) return;
        switch (mode)
        {
            case NameMode.Exact:
                foreach (var n in low) { _set.Add(n); _set.Add(Path.GetFileNameWithoutExtension(n)); }
                break;
            case NameMode.Id:
                foreach (var n in low) _set.Add(n);
                break;
            case NameMode.Contains:
                _aho = new AhoCorasick(low);
                break;
            case NameMode.Wildcard:
                var pats = low.Select(p => p.IndexOfAny(new[] { '*', '?' }) >= 0 ? p : "*" + p + "*")
                              .Select(p => "^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$");
                _re = new Regex(string.Join("|", pats), RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline);
                break;
        }
    }

    public bool Match(string name, bool isDir = false)
    {
        if (_matchAll) return true;
        var low = name.ToLowerInvariant();
        var stem = isDir ? low : Path.GetFileNameWithoutExtension(low);
        switch (Mode)
        {
            case NameMode.Exact: return _set.Contains(low) || _set.Contains(stem);
            case NameMode.Contains: return _aho!.Any(low);
            case NameMode.Wildcard: return _re!.IsMatch(name);
            default:
                var id = IdUtils.ExtractId(stem, _prefix, _length);
                return id != null && _set.Contains(id.ToLowerInvariant());
        }
    }
}

public enum DateField { Modified, Created }

/// <summary>Lọc theo ngày sinh/sửa file (cả ngày đầu và ngày cuối).</summary>
public sealed class DateFilter
{
    private readonly DateTime? _lo, _hi;
    public DateField Field { get; }
    public bool IsActive => _lo != null || _hi != null;

    public DateFilter() { }
    public DateFilter(DateField field, DateTime? from, DateTime? to)
    {
        Field = field;
        _lo = from?.Date;
        _hi = to?.Date.AddDays(1).AddTicks(-1);
    }

    public bool Match(FileSystemInfo fi)
    {
        if (!IsActive) return true;
        var t = Field == DateField.Created ? fi.CreationTime : fi.LastWriteTime;
        return (_lo == null || t >= _lo) && (_hi == null || t <= _hi);
    }
}
