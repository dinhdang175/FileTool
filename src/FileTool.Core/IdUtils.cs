using System.Text;

namespace FileTool.Core;

/// <summary>Chuẩn hóa danh sách tên / ID nhập vào.</summary>
public static class IdUtils
{
    private static readonly char[] Seps = { '\r', '\n', '\t', ',', ';' };

    public static List<string> SplitLines(string? text) =>
        string.IsNullOrEmpty(text)
            ? new()
            : text.Split(Seps, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

    /// <summary>Cắt ID theo prefix + độ dài (tính cả prefix). prefix rỗng → nguyên chuỗi. Không có → null.</summary>
    public static string? ExtractId(string name, string? prefix = null, int length = 0)
    {
        var s = name.Trim();
        if (string.IsNullOrEmpty(prefix)) return s.Length == 0 ? null : s;
        int pos = s.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (pos < 0) return null;
        if (length <= 0) return s[pos..];
        return s.Length < pos + length ? null : s.Substring(pos, length);
    }

    /// <summary>Strip, cắt ID, bỏ trùng không phân biệt hoa thường, giữ thứ tự.</summary>
    public static List<string> ExtractIds(IEnumerable<string> items, string? prefix = null, int length = 0)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var res = new List<string>();
        foreach (var it in items)
        {
            var v = ExtractId(it, prefix, length);
            if (v != null && seen.Add(v)) res.Add(v);
        }
        return res;
    }

    /// <summary>Đọc danh sách từ .txt/.csv (mỗi dòng 1 giá trị) hoặc Excel (cột A sheet đầu).</summary>
    public static List<string> ReadListFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".xlsx" or ".xlsm" or ".xls")
        {
            var res = new List<string>();
            foreach (var row in ExcelReader.ReadFirstSheet(path))
                if (row.Count > 0 && row[0].Trim() is { Length: > 0 } v) res.Add(v);
            return res;
        }
        return SplitLines(TextFile.Read(path));
    }
}

internal static class TextFile
{
    static TextFile() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Đọc file text: UTF-8 (có/không BOM), không hợp lệ thì Windows-1252.</summary>
    public static string Read(string path)
    {
        var raw = File.ReadAllBytes(path);
        return Decode(raw);
    }

    public static string Decode(byte[] raw)
    {
        try { return new UTF8Encoding(false, true).GetString(raw).TrimStart('﻿'); }
        catch (DecoderFallbackException)
        {
            try { return Encoding.GetEncoding(1252).GetString(raw); }
            catch { return Encoding.Latin1.GetString(raw); }
        }
    }
}
