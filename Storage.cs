using System.IO;
using System.Text.Json;

namespace DeskCalendar;

/// <summary>%APPDATA%\DeskCalendar 아래에 JSON으로 저장한다.</summary>
internal static class Storage
{
    /// <summary>
    /// 데이터 폴더. 테스트할 때는 DESKCALENDAR_DATA 환경 변수로 다른 폴더를 쓸 수 있다
    /// (그때는 단일 실행 잠금도 따로 잡아서, 평소 쓰는 달력과 같이 띄울 수 있음).
    /// </summary>
    public static readonly string Folder =
        Environment.GetEnvironmentVariable("DESKCALENDAR_DATA") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskCalendar");

    public static bool IsCustomFolder => Environment.GetEnvironmentVariable("DESKCALENDAR_DATA") is { Length: > 0 };

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 한글을 그대로 저장
    };

    public static T? Load<T>(string fileName) where T : class
    {
        var path = Path.Combine(Folder, fileName);
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (Exception)
        {
            // 파일이 깨졌으면 덮어쓰기 전에 백업해 둔다(메모 유실 방지)
            File.Copy(path, path + $".broken-{DateTime.Now:yyyyMMddHHmmss}", overwrite: true);
            return null;
        }
    }

    public static void Save<T>(string fileName, T value)
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, fileName);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, overwrite: true); // 저장 도중 꺼져도 원본이 반쯤 쓰이지 않게
    }
}

internal sealed class MemoStore
{
    private const string FileName = "memos.json";
    private readonly Dictionary<string, string> _memos;

    public MemoStore()
    {
        _memos = Storage.Load<Dictionary<string, string>>(FileName) ?? new();
    }

    // Windows 지역 형식(예: 태국 불기)과 상관없이 항상 서기 날짜로 저장한다
    private static string Key(DateTime date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public string Get(DateTime date) => _memos.TryGetValue(Key(date), out var text) ? text : "";

    public void Set(DateTime date, string text)
    {
        text = text.TrimEnd();
        if (text.Length == 0) _memos.Remove(Key(date));
        else _memos[Key(date)] = text;
        Storage.Save(FileName, _memos);
    }
}

internal sealed class WindowSettings
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}
