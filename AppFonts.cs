using System.IO;
using System.Windows.Media;

namespace DeskCalendar;

/// <summary>
/// 앱과 함께 배포하는 글꼴(실행 파일 옆 Fonts 폴더)을 쓰게 해 준다.
/// PC에 글꼴이 설치돼 있지 않아도 Pretendard / Cafe24 써라운드가 같은 모양으로 보인다.
/// </summary>
internal static class AppFonts
{
    /// <summary>Fonts 폴더에 들어 있는 글꼴 이름(설정에 저장되는 이름 → 파일 안의 실제 이름)</summary>
    private static readonly Dictionary<string, string> Bundled = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Pretendard"] = "Pretendard",
        ["Pretendard Variable"] = "Pretendard", // 굵기별 파일을 넣었으므로 같은 글꼴로 취급
        ["Cafe24 Ssurround"] = "Cafe24 Ssurround",
    };

    private static readonly Uri? FolderUri = FindFolder();

    // 같은 글꼴을 설정이 바뀔 때마다 새로 만들지 않도록 모아 둔다
    private static readonly Dictionary<string, FontFamily> Cache = new();

    private static Uri? FindFolder()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Fonts");
        return Directory.Exists(dir) ? new Uri(dir + Path.DirectorySeparatorChar) : null;
    }

    /// <summary>
    /// "Pretendard, Malgun Gothic"처럼 쉼표로 이어진 글꼴 목록을 FontFamily로 만든다.
    /// 목록 안에 함께 배포하는 글꼴이 있으면 그 자리는 Fonts 폴더의 파일을 가리키게 바꾼다.
    /// </summary>
    public static FontFamily Create(string chain)
    {
        if (Cache.TryGetValue(chain, out var cached)) return cached;

        FontFamily family;
        if (FolderUri is null)
        {
            family = new FontFamily(chain);
        }
        else
        {
            var names = new List<string>();
            foreach (var raw in chain.Split(','))
            {
                var name = raw.Trim();
                if (name.Length == 0) continue;
                var resolved = Bundled.TryGetValue(name, out var real) ? "./#" + real : name;
                if (!names.Contains(resolved)) names.Add(resolved);
            }
            family = new FontFamily(FolderUri, string.Join(", ", names));
        }

        Cache[chain] = family;
        return family;
    }
}
