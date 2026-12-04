using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskCalendar;

/// <summary>
/// 사용자 설정. 값이 바뀌면 PropertyChanged로 달력에 바로 반영되고, 잠시 뒤 settings.json에 저장된다.
/// </summary>
public sealed class AppSettings : INotifyPropertyChanged
{
    private const string FileName = "settings.json";

    /// <summary>테마 구조가 바뀔 때 올린다. 예전 설정 파일이면 새 기본 테마로 옮겨 준다.</summary>
    private const int CurrentThemeVersion = 2;

    public const string DefaultBodyFont = "Pretendard Variable, Pretendard, Malgun Gothic";
    public const string DefaultTitleFont = "Cafe24 Ssurround, Cafe24 Ssurround air, Malgun Gothic";

    // 처음 쓸 때 불러온다(정적 필드 초기화 순서 때문에 Presets보다 먼저 만들어지지 않게)
    private static AppSettings? _current;
    public static AppSettings Current => _current ??= LoadOrCreate();

    private static AppSettings LoadOrCreate()
    {
        var s = Storage.Load<AppSettings>(FileName);
        if (s == null) return new AppSettings { ThemeVersion = CurrentThemeVersion };

        if (s.ThemeVersion < CurrentThemeVersion)
        {
            s.ApplyPreset(Presets[0]);
            s.FontFamily = DefaultBodyFont;
            s.TitleFontFamily = DefaultTitleFont;
            s.ThemeVersion = CurrentThemeVersion;
        }
        return s;
    }

    public int ThemeVersion { get; set; }

    // ── 테마 (기본값: 한별 핑크) ──
    private string _backgroundColor = "#FFE1EC";
    private double _backgroundOpacity = 0.94;
    private string _cellColor = "#FFFFFF";
    private double _cellOpacity = 1.0;
    private string _borderColor = "#FFBFD6";
    private string _textColor = "#5C2340";
    private string _accentColor = "#D6336C";
    private string _sundayColor = "#D6336C";
    private string _saturdayColor = "#5E7CE2";
    private string _holidayColor = "#D6336C";
    private string _dayOffColor = "#E2DEE0";
    private bool _showHearts = true;

    public string BackgroundColor { get => _backgroundColor; set => Set(ref _backgroundColor, value); }
    /// <summary>0.05~1. 0이면 그 부분이 클릭되지 않으므로 최소 5%.</summary>
    public double BackgroundOpacity { get => _backgroundOpacity; set => Set(ref _backgroundOpacity, Math.Clamp(value, 0.05, 1.0)); }
    public string CellColor { get => _cellColor; set => Set(ref _cellColor, value); }
    public double CellOpacity { get => _cellOpacity; set => Set(ref _cellOpacity, Math.Clamp(value, 0.05, 1.0)); }
    public string BorderColor { get => _borderColor; set => Set(ref _borderColor, value); }
    public string TextColor { get => _textColor; set => Set(ref _textColor, value); }
    public string AccentColor { get => _accentColor; set => Set(ref _accentColor, value); }
    public string SundayColor { get => _sundayColor; set => Set(ref _sundayColor, value); }
    public string SaturdayColor { get => _saturdayColor; set => Set(ref _saturdayColor, value); }
    public string HolidayColor { get => _holidayColor; set => Set(ref _holidayColor, value); }
    /// <summary>휴무 칸 배경색(회색 계열)</summary>
    public string DayOffColor { get => _dayOffColor; set => Set(ref _dayOffColor, value); }
    public bool ShowHearts { get => _showHearts; set => Set(ref _showHearts, value); }

    // ── 글꼴 ──
    private string _fontFamily = DefaultBodyFont;
    private string _titleFontFamily = DefaultTitleFont;
    private double _titleFontSize = 30;
    private double _dayFontSize = 15;
    private double _memoFontSize = 12;

    /// <summary>본문(메모·휴일 이름) 글꼴</summary>
    public string FontFamily { get => _fontFamily; set => Set(ref _fontFamily, value); }
    /// <summary>제목·날짜 숫자·요일 글꼴</summary>
    public string TitleFontFamily { get => _titleFontFamily; set => Set(ref _titleFontFamily, value); }
    public double TitleFontSize { get => _titleFontSize; set => Set(ref _titleFontSize, Math.Clamp(Math.Round(value), 14, 48)); }
    public double DayFontSize { get => _dayFontSize; set => Set(ref _dayFontSize, Math.Clamp(Math.Round(value), 9, 28)); }
    public double MemoFontSize { get => _memoFontSize; set => Set(ref _memoFontSize, Math.Clamp(Math.Round(value), 8, 24)); }

    // ── 달력 ──
    private bool _weekStartsMonday;
    private bool _showOtherMonthDays = true;
    private bool _showGridLines = true;
    private bool _showHolidays = true;

    public bool WeekStartsMonday
    {
        get => _weekStartsMonday;
        set { if (Set(ref _weekStartsMonday, value)) OnPropertyChanged(nameof(WeekStartsSunday)); }
    }
    /// <summary>라디오 버튼 바인딩용(WeekStartsMonday의 반대). 저장하지 않음.</summary>
    [JsonIgnore]
    public bool WeekStartsSunday { get => !_weekStartsMonday; set => WeekStartsMonday = !value; }
    public bool ShowOtherMonthDays { get => _showOtherMonthDays; set => Set(ref _showOtherMonthDays, value); }
    /// <summary>칸 테두리 표시</summary>
    public bool ShowGridLines { get => _showGridLines; set => Set(ref _showGridLines, value); }
    public bool ShowHolidays { get => _showHolidays; set => Set(ref _showHolidays, value); }

    // ── 창 ──
    private bool _lockPosition;
    public bool LockPosition { get => _lockPosition; set => Set(ref _lockPosition, value); }

    // ── 프리셋 ──
    public sealed record Preset(
        string Name, string Background, double Opacity, string Cell, double CellOpacity, string Border,
        string Text, string Accent, string Sunday, string Saturday, string Holiday, bool Hearts, string DayOff);

    public static IReadOnlyList<Preset> Presets { get; } =
    [
        new("한별 핑크", "#FFE1EC", 0.94, "#FFFFFF", 1.00, "#FFBFD6", "#5C2340", "#D6336C", "#D6336C", "#5E7CE2", "#D6336C", true, "#E2DEE0"),
        new("코랄", "#FFE9E4", 0.94, "#FFFFFF", 1.00, "#FFC4B8", "#5A2A22", "#FF7F73", "#C73A2E", "#4F7BD9", "#C73A2E", true, "#E3DFDE"),
        new("라이트", "#F4F5F7", 0.92, "#FFFFFF", 1.00, "#DDE1E6", "#1E1E1E", "#2F6FEB", "#D93025", "#1A73E8", "#D93025", false, "#E1E3E6"),
        new("민트", "#E3F4EC", 0.92, "#FFFFFF", 1.00, "#B5E0CB", "#1F4030", "#2E9E6B", "#D6336C", "#3F7FD9", "#D6336C", false, "#DFE3E1"),
        new("다크", "#101820", 0.72, "#1A2430", 0.90, "#2C3A4A", "#EEF2F7", "#4C8DFF", "#FF8080", "#80B4FF", "#FF8080", false, "#3A3F46"),
        new("미드나잇", "#0B1E3F", 0.75, "#12294F", 0.90, "#23406E", "#EAF2FF", "#5AC8FA", "#FF8A80", "#8AB4F8", "#FF8A80", false, "#353D4C"),
        new("투명", "#000000", 0.05, "#000000", 0.22, "#55FFFFFF", "#FFFFFF", "#FF6FA5", "#FF8FA8", "#9AB8FF", "#FF8FA8", false, "#808080"),
    ];

    public void ApplyPreset(Preset p)
    {
        BackgroundColor = p.Background;
        BackgroundOpacity = p.Opacity;
        CellColor = p.Cell;
        CellOpacity = p.CellOpacity;
        BorderColor = p.Border;
        TextColor = p.Text;
        AccentColor = p.Accent;
        SundayColor = p.Sunday;
        SaturdayColor = p.Saturday;
        HolidayColor = p.Holiday;
        ShowHearts = p.Hearts;
        DayOffColor = p.DayOff;
    }

    public void ResetToDefaults()
    {
        var d = new AppSettings();
        foreach (var prop in typeof(AppSettings).GetProperties())
        {
            if (prop.Name == nameof(ThemeVersion)) continue;
            if (prop.CanWrite && prop.CanRead && prop.GetIndexParameters().Length == 0 &&
                prop.GetCustomAttributes(typeof(JsonIgnoreAttribute), false).Length == 0)
                prop.SetValue(this, prop.GetValue(d));
        }
    }

    // ── 색 문자열 → Color (잘못된 값이면 기본값) ──
    public static Color ParseColor(string? hex, Color fallback)
    {
        try { return hex is null ? fallback : (Color)ColorConverter.ConvertFromString(hex); }
        catch (FormatException) { return fallback; }
    }

    public static bool IsValidColor(string? hex)
    {
        try { return hex is not null && ColorConverter.ConvertFromString(hex) is Color; }
        catch (FormatException) { return false; }
    }

    // ── 변경 알림 + 지연 저장 ──
    public event PropertyChangedEventHandler? PropertyChanged;

    private DispatcherTimer? _saveTimer;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        // 슬라이더를 끄는 동안 매번 쓰지 않도록 0.5초 모아서 저장
        if (System.Windows.Application.Current is null) return;
        _saveTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background,
            (_, _) => { _saveTimer!.Stop(); SaveNow(); }, System.Windows.Application.Current.Dispatcher);
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer?.Stop();
        Storage.Save(FileName, this);
    }
}
