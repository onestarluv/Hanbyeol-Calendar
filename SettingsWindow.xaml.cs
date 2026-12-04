using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
namespace DeskCalendar;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly MainWindow _calendar;
    private bool _loadingAutoStart;
    private bool _syncingCellSize;

    public sealed record FontItem(string Source, string Display, FontFamily Family);

    public SettingsWindow(AppSettings settings, MainWindow calendar)
    {
        InitializeComponent();
        _settings = settings;
        _calendar = calendar;

        // 설정 창 글꼴도 프로그램에 든 글꼴로(XAML에 적힌 이름은 PC에 설치된 글꼴만 찾는다)
        FontFamily = AppFonts.Create(AppSettings.DefaultBodyFont);
        Resources["Display"] = AppFonts.Create(AppSettings.DefaultTitleFont);

        // 칸 크기 슬라이더 ↔ 달력 창 크기 (창을 직접 끌어 바꿔도 슬라이더가 따라온다)
        SyncCellSize();
        calendar.CellSizeChanged += SyncCellSize;
        Closed += (_, _) => calendar.CellSizeChanged -= SyncCellSize;

        PresetList.ItemsSource = AppSettings.Presets;
        TitleFontCombo.ItemsSource = LoadFonts(settings.TitleFontFamily, AppSettings.DefaultTitleFont, "기본 (Cafe24 써라운드)");
        FontCombo.ItemsSource = LoadFonts(settings.FontFamily, AppSettings.DefaultBodyFont, "기본 (Pretendard)");
        DataContext = settings;

        FontHint.Text = "기본 글꼴(Pretendard, Cafe24 써라운드)은 프로그램에 들어 있어서 따로 설치하지 않아도 돼요.";

        _loadingAutoStart = true;
        AutoStartCheck.IsChecked = AutoStart.IsEnabled();
        _loadingAutoStart = false;

        VersionText.Text = Updater.VersionText;
    }

    /// <summary>설치된 글꼴 목록. 한글 이름이 있으면 한글로 보여 준다(예: Malgun Gothic → 맑은 고딕).</summary>
    private static List<FontItem> LoadFonts(string current, string defaultChain, string defaultLabel)
    {
        var ko = XmlLanguage.GetLanguage("ko-kr");
        var items = Fonts.SystemFontFamilies
            .Select(f => new FontItem(f.Source, f.FamilyNames.TryGetValue(ko, out var name) ? name : f.Source, f))
            .GroupBy(f => f.Source).Select(g => g.First())
            .OrderBy(f => f.Display, StringComparer.CurrentCulture)
            .ToList();

        // 맨 위: 기본 글꼴 묶음(없으면 다음 글꼴로 대체)
        items.Insert(0, new FontItem(defaultChain, defaultLabel, AppFonts.Create(defaultChain)));

        // 지금 설정된 글꼴이 목록에 없으면(삭제됨 등) 그래도 선택 상태로 보이게 추가
        if (items.All(f => f.Source != current))
            items.Insert(1, new FontItem(current, current, AppFonts.Create(current)));
        return items;
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).DataContext is AppSettings.Preset preset)
            _settings.ApplyPreset(preset);
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this, "모든 설정을 기본값으로 되돌릴까요?\n(메모는 지워지지 않아요)",
            "기본값으로 되돌리기", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.OK) _settings.ResetToDefaults();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // ── 칸 크기 ──

    private void SyncCellSize()
    {
        var size = _calendar.CellSize;
        _syncingCellSize = true;
        CellWidthSlider.Value = Math.Round(size.Width);
        CellHeightSlider.Value = Math.Round(size.Height);
        _syncingCellSize = false;
        // 슬라이더는 5 단위로 맞춰지므로 숫자는 실제 크기를 보여 준다
        CellWidthText.Text = $"{size.Width:0}px";
        CellHeightText.Text = $"{size.Height:0}px";
    }

    private void CellSize_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // InitializeComponent 도중(필드가 아직 null)이나 창 크기를 따라 슬라이더를 맞추는 중이면 무시
        if (_calendar is null || _syncingCellSize) return;
        if (sender == CellWidthSlider) _calendar.SetCellSize(e.NewValue, null);
        else _calendar.SetCellSize(null, e.NewValue);

        // 화면 크기 때문에 원하는 만큼 못 커졌으면 슬라이더를 실제 크기로 되돌린다
        if (!_resyncQueued)
        {
            _resyncQueued = true;
            Dispatcher.BeginInvoke(() => { _resyncQueued = false; SyncCellSize(); },
                System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    private bool _resyncQueued;

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        try { await Updater.CheckAsync(userInitiated: true); }
        finally { button.IsEnabled = true; }
    }

    // ── Windows 시작 시 자동 실행 ──

    private void AutoStart_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingAutoStart) return;
        try
        {
            if (AutoStartCheck.IsChecked == true) AutoStart.Enable();
            else AutoStart.Disable();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "자동 실행 설정을 바꾸지 못했어요.\n" + ex.Message, "오류",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
