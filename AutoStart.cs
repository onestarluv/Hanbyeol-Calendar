using Microsoft.Win32;

namespace DeskCalendar;

/// <summary>Windows 시작 시 자동 실행 (현재 사용자 레지스트리 Run 키)</summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DeskCalendar";

    private static string? CurrentPath => Environment.ProcessPath;

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string path &&
               string.Equals(path.Trim('"'), CurrentPath, StringComparison.OrdinalIgnoreCase);
    }

    public static void Enable()
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        key.SetValue(ValueName, $"\"{CurrentPath}\"");
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>
    /// 자동 실행이 켜져 있는데 예전 위치(예: 개발 빌드 폴더)를 가리키면 지금 설치본 위치로 고친다.
    /// 설치본으로 실행됐을 때만 부른다.
    /// </summary>
    public static void FixStalePath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key?.GetValue(ValueName) is string path &&
            !string.Equals(path.Trim('"'), CurrentPath, StringComparison.OrdinalIgnoreCase))
            key.SetValue(ValueName, $"\"{CurrentPath}\"");
    }
}
