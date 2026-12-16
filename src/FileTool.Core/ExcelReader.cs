using ExcelDataReader;

namespace FileTool.Core;

internal static class ExcelReader
{
    static ExcelReader() => System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

    public static string Fmt(object? v) => v switch
    {
        null => "",
        double d when d == Math.Floor(d) && Math.Abs(d) < 1e15 => ((long)d).ToString(),
        double d => d.ToString(System.Globalization.CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss"),
        _ => v.ToString() ?? ""
    };

    /// <summary>Đọc từng sheet: (tên sheet, các dòng, mỗi dòng là list ô dạng chuỗi).</summary>
    public static IEnumerable<(string Sheet, List<List<string>> Rows)> ReadAll(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var rd = ExcelReaderFactory.CreateReader(fs);
        do
        {
            var rows = new List<List<string>>();
            while (rd.Read())
            {
                var r = new List<string>(rd.FieldCount);
                for (int i = 0; i < rd.FieldCount; i++) r.Add(Fmt(rd.GetValue(i)));
                rows.Add(r);
            }
            yield return (rd.Name, rows);
        } while (rd.NextResult());
    }

    public static List<List<string>> ReadFirstSheet(string path) =>
        ReadAll(path).Select(s => s.Rows).FirstOrDefault() ?? new();
}
