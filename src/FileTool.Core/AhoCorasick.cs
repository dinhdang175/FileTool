namespace FileTool.Core;

/// <summary>Tìm nhiều từ khóa trong 1 lần quét chuỗi (không phân biệt hoa thường). Hàng nghìn từ khóa vẫn nhanh.</summary>
public sealed class AhoCorasick
{
    private readonly List<Dictionary<char, int>> _next = new() { new() };
    private readonly List<int> _fail = new() { 0 };
    private readonly List<List<string>?> _out = new() { null };

    public AhoCorasick(IEnumerable<string> words)
    {
        foreach (var w in words)
        {
            if (string.IsNullOrEmpty(w)) continue;
            var key = w.ToLowerInvariant();
            int s = 0;
            foreach (var c in key)
            {
                if (!_next[s].TryGetValue(c, out var n))
                {
                    n = _next.Count;
                    _next.Add(new()); _fail.Add(0); _out.Add(null);
                    _next[s][c] = n;
                }
                s = n;
            }
            (_out[s] ??= new()).Add(key);
        }
        var q = new Queue<int>();
        foreach (var n in _next[0].Values) q.Enqueue(n);
        while (q.Count > 0)
        {
            int s = q.Dequeue();
            foreach (var (c, n) in _next[s])
            {
                q.Enqueue(n);
                int f = _fail[s];
                while (f != 0 && !_next[f].ContainsKey(c)) f = _fail[f];
                _fail[n] = _next[f].TryGetValue(c, out var t) && t != n ? t : 0;
                if (_out[_fail[n]] is { } o) (_out[n] ??= new()).AddRange(o);
            }
        }
    }

    private int Step(int s, char c)
    {
        while (s != 0 && !_next[s].ContainsKey(c)) s = _fail[s];
        return _next[s].TryGetValue(c, out var n) ? n : 0;
    }

    /// <summary>Có từ khóa nào xuất hiện trong text (text phải là chữ thường).</summary>
    public bool Any(string textLower)
    {
        int s = 0;
        foreach (var c in textLower)
        {
            s = Step(s, c);
            if (_out[s] != null) return true;
        }
        return false;
    }

    /// <summary>Các từ khóa (chữ thường) xuất hiện trong text (text phải là chữ thường).</summary>
    public HashSet<string> Find(string textLower)
    {
        var res = new HashSet<string>();
        int s = 0;
        foreach (var c in textLower)
        {
            s = Step(s, c);
            if (_out[s] is { } o) foreach (var w in o) res.Add(w);
        }
        return res;
    }
}
