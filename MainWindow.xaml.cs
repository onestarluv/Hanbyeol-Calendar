using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskCalendar;

public partial class MainWindow : Window
{
    private const string BoundsFile = "window.json";
    private static readonly string[] DayNames = ["일", "월", "화", "수", "목", "금", "토"];

    private readonly AppSettings _settings = AppSettings.Current;
    private readonly MemoStore _memos = new();
    private readonly HolidayStore _holidays = new();
    private readonly DispatcherTimer _saveBoundsTimer;
    private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private TextBox? _editor;
    private DateTime _editingDate;
    private SettingsWindow? _settingsWindow;

    // 현재 테마에서 만든 브러시·글꼴 (설정이 바뀌면 ApplySettings에서 다시 만든다)
    private Brush _textBrush = Brushes.Black;
    private Brush _mutedBrush = Brushes.Gray;
    private Brush _sundayBrush = Brushes.Red;
    private Brush _saturdayBrush = Brushes.Blue;
    private Brush _holidayBrush = Brushes.Red;
    private Brush _accentBrush = Brushes.DeepPink;
    private Brush _onAccentBrush = Brushes.White;
    private Brush _lineBrush = Brushes.Pink;
    private Brush _paperBrush = Brushes.White;
    private Brush _paperHoverBrush = Brushes.White;
    private Brush _dayOffBrush = Brushes.LightGray;
    private Brush _dayOffHoverBrush = Brushes.LightGray;
    private Brush _dayOffTagBrush = Brushes.Gray;
    private FontFamily _titleFont = new("Malgun Gothic");
    private FontFamily _bodyFont = new("Malgun Gothic");

    public MainWindow()
    {
        InitializeComponent();
        LoadBounds();

        _saveBoundsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveBoundsTimer.Tick += (_, _) => { _saveBoundsTimer.Stop(); SaveBounds(); };
        SizeChanged += (_, _) => { _saveBoundsTimer.Stop(); _saveBoundsTimer.Start(); };
        DayGrid.SizeChanged += (_, _) => CellSizeChanged?.Invoke();
        LocationChanged += (_, _) => { _saveBoundsTimer.Stop(); _saveBoundsTimer.Start(); };
        Deactivated += (_, _) => { CommitEdit(); MemoryTrim.Schedule(); };

        _settings.PropertyChanged += Settings_PropertyChanged;
        ApplySettings();

        // 자정이 지나면 '오늘' 표시를 갱신
        var midnight = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        var lastDay = DateTime.Today;
        midnight.Tick += (_, _) =>
        {
            if (DateTime.Today != lastDay) { lastDay = DateTime.Today; Render(); }
        };
        midnight.Start();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DesktopPin.Pin(this);
    }

    // ───────────── 설정 반영 ─────────────

    private void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e) => ApplySettings();

    private void ApplySettings()
    {
        var s = _settings;
        var bg = AppSettings.ParseColor(s.BackgroundColor, Color.FromRgb(0xFF, 0xE1, 0xEC));
        var paper = AppSettings.ParseColor(s.CellColor, Colors.White);
        var line = AppSettings.ParseColor(s.BorderColor, Color.FromRgb(0xFF, 0xBF, 0xD6));
        var text = AppSettings.ParseColor(s.TextColor, Color.FromRgb(0x5C, 0x23, 0x40));
        var accent = AppSettings.ParseColor(s.AccentColor, Color.FromRgb(0xD6, 0x33, 0x6C));

        _textBrush = Solid(text);
        _mutedBrush = Solid(text, 0.62);
        _sundayBrush = Solid(AppSettings.ParseColor(s.SundayColor, accent));
        _saturdayBrush = Solid(AppSettings.ParseColor(s.SaturdayColor, Color.FromRgb(0x5E, 0x7C, 0xE2)));
        _holidayBrush = Solid(AppSettings.ParseColor(s.HolidayColor, accent));
        _accentBrush = Solid(accent);
        _onAccentBrush = Solid(IsLight(accent) ? Color.FromRgb(0x2A, 0x10, 0x1C) : Colors.White);
        _lineBrush = Solid(line);
        _paperBrush = Solid(paper, s.CellOpacity);
        _paperHoverBrush = Solid(Blend(paper, line, 0.22), Math.Min(1, s.CellOpacity + 0.1));
        var dayOff = AppSettings.ParseColor(s.DayOffColor, Color.FromRgb(0xE2, 0xDE, 0xE0));
        _dayOffBrush = Solid(dayOff, s.CellOpacity);
        _dayOffHoverBrush = Solid(Blend(dayOff, text, 0.08), Math.Min(1, s.CellOpacity + 0.1));
        _dayOffTagBrush = Solid(paper, 0.85); // 회색 칸 위에서 밝게 떠 보이도록 흰 바탕

        // 바깥 카드: 배경(+하트 무늬) / 분홍 테두리 / 아래로 깔리는 단색 그림자
        RootBorder.Background = s.ShowHearts ? HeartPattern(bg, s.BackgroundOpacity, line) : Solid(bg, s.BackgroundOpacity);
        RootBorder.BorderBrush = Solid(line, Math.Max(s.BackgroundOpacity, line.A / 255.0 * 0.9));
        ShadowBorder.Background = Solid(line, Math.Min(1, s.BackgroundOpacity + 0.05));

        Resources["Accent"] = _accentBrush;
        Resources["OnAccent"] = _onAccentBrush;
        Resources["Line"] = _lineBrush;
        Resources["Paper"] = Solid(paper);
        Resources["PaperHover"] = _paperHoverBrush;

        _titleFont = AppFonts.Create(s.TitleFontFamily);
        _bodyFont = AppFonts.Create(s.FontFamily);
        FontFamily = _bodyFont;

        CaptionText.Foreground = _mutedBrush;
        MonthTitle.FontFamily = _titleFont;
        MonthTitle.Foreground = _accentBrush;
        MonthTitle.FontSize = s.TitleFontSize;
        YearText.FontFamily = _titleFont;
        YearText.Foreground = _mutedBrush;
        YearText.FontSize = Math.Max(12, s.TitleFontSize * 0.5);

        ResizeMode = s.LockPosition ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;

        BuildWeekdayRow();
        Render();
    }

    // ───────────── 달력 그리기 ─────────────

    private int FirstDayOfWeek => _settings.WeekStartsMonday ? 1 : 0; // 0=일요일, 1=월요일

    private void BuildWeekdayRow()
    {
        WeekdayRow.Children.Clear();
        for (int i = 0; i < 7; i++)
        {
            var dow = (DayOfWeek)((i + FirstDayOfWeek) % 7);
            WeekdayRow.Children.Add(new TextBlock
            {
                Text = DayNames[(int)dow],
                FontFamily = _titleFont,
                FontSize = Math.Max(11, _settings.DayFontSize - 1),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(12, 0, 0, 0),
                Foreground = dow switch
                {
                    DayOfWeek.Sunday => _sundayBrush,
                    DayOfWeek.Saturday => _saturdayBrush,
                    _ => _mutedBrush,
                },
            });
        }
    }

    private void Render()
    {
        CommitEdit();
        MonthTitle.Text = $"{_month.Month}월";
        YearText.Text = _month.Year.ToString();
        DayGrid.Children.Clear();

        int offset = ((int)_month.DayOfWeek - FirstDayOfWeek + 7) % 7;
        var start = _month.AddDays(-offset);
        for (int i = 0; i < 42; i++)
            DayGrid.Children.Add(CreateCell(start.AddDays(i)));
    }

    private Border CreateCell(DateTime date)
    {
        bool inMonth = date.Month == _month.Month;
        bool isToday = date == DateTime.Today;

        var cell = new Border
        {
            Margin = new Thickness(3),
            CornerRadius = new CornerRadius(14),
            Tag = date,
            Background = Brushes.Transparent,
        };

        // 다른 달 날짜를 숨기는 설정이면 빈 칸
        if (!inMonth && !_settings.ShowOtherMonthDays)
            return cell;

        string? holiday = _holidays.NameFor(date, _settings.ShowHolidays);

        var dayBrush = holiday != null ? _holidayBrush : date.DayOfWeek switch
        {
            DayOfWeek.Sunday => _sundayBrush,
            DayOfWeek.Saturday => _saturdayBrush,
            _ => _textBrush,
        };

        double badgeSize = _settings.DayFontSize * 1.9;
        var dayBadge = new Border
        {
            Width = badgeSize,
            Height = badgeSize,
            CornerRadius = new CornerRadius(badgeSize / 2),
            Background = isToday ? _accentBrush : Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Text = date.Day.ToString(),
                FontFamily = _titleFont,
                FontSize = _settings.DayFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = isToday ? _onAccentBrush : dayBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

        bool dayOff = _holidays.IsDayOff(date);

        var top = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(dayBadge, Dock.Left);
        top.Children.Add(dayBadge);
        if (dayOff)
        {
            // 오른쪽 위 작은 '휴무' 꼬리표
            var tag = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = _dayOffTagBrush,
                Padding = new Thickness(7, 1, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "휴무",
                    FontSize = Math.Max(9, _settings.MemoFontSize - 1),
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _mutedBrush,
                    Opacity = 0.85,
                },
            };
            DockPanel.SetDock(tag, Dock.Right);
            top.Children.Add(tag);
        }
        if (holiday != null)
        {
            top.Children.Add(new TextBlock
            {
                Text = holiday,
                FontSize = Math.Max(9, _settings.MemoFontSize - 1),
                FontWeight = FontWeights.Bold,
                Foreground = _holidayBrush,
                Margin = new Thickness(4, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = holiday,
            });
        }

        var memo = new TextBlock
        {
            Text = _memos.Get(date),
            FontSize = _settings.MemoFontSize,
            Foreground = _textBrush,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 2, 2, 0),
        };

        var content = new Grid { Margin = new Thickness(5, 4, 5, 4) };
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(memo, 1);
        content.Children.Add(top);
        content.Children.Add(memo);

        var normalBrush = dayOff ? _dayOffBrush : _paperBrush;
        var hoverBrush = dayOff ? _dayOffHoverBrush : _paperHoverBrush;

        cell.Child = content;
        cell.Background = normalBrush;
        cell.BorderBrush = isToday ? _accentBrush : _lineBrush;
        cell.BorderThickness = new Thickness(isToday ? 2.5 : _settings.ShowGridLines ? 2 : 0);
        cell.Opacity = inMonth ? 1.0 : 0.45;
        cell.ToolTip = "더블클릭: 메모 입력 (Enter 저장 · Shift+Enter 줄바꿈)\n우클릭: 휴일 · 휴무 지정 / 해제";
        cell.MouseEnter += (_, _) => { if (_editor == null) cell.Background = hoverBrush; };
        cell.MouseLeave += (_, _) => cell.Background = normalBrush;
        cell.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { BeginEdit(date); e.Handled = true; }
        };
        cell.MouseRightButtonUp += (_, e) => { ShowDayMenu(cell, date); e.Handled = true; };
        return cell;
    }

    // ───────────── 날짜 우클릭 메뉴 (휴일 지정/해제) ─────────────

    private void ShowDayMenu(Border cell, DateTime date)
    {
        CommitEdit();

        string? official = _holidays.Official(date);
        string? custom = _holidays.Custom(date);
        bool disabled = _holidays.IsDisabled(date);

        var menu = new ContextMenu { PlacementTarget = this };
        MenuItem Item(string header, Action onClick)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => onClick();
            menu.Items.Add(item);
            return item;
        }

        var title = $"{date:M월 d일} ({DayNames[(int)date.DayOfWeek]})";
        string? shown = custom ?? (disabled || !_settings.ShowHolidays ? null : official);
        if (shown != null) title += $"  ·  {shown}";
        menu.Items.Add(new MenuItem { Header = title, IsEnabled = false, FontWeight = FontWeights.Bold });
        menu.Items.Add(new Separator());

        Item("메모 입력", () => BeginEdit(date));
        if (_memos.Get(date).Length > 0)
            Item("메모 지우기", () => { _memos.Set(date, ""); Render(); });
        menu.Items.Add(new Separator());

        if (custom != null)
        {
            Item("휴일 이름 바꾸기...", () =>
            {
                if (InputDialog.Ask("휴일 이름 바꾸기", $"{date:yyyy년 M월 d일}", custom) is { } name)
                { _holidays.SetCustom(date, name); Render(); }
            });
            Item("내 휴일 지정 해제", () => { _holidays.RemoveCustom(date); Render(); });
        }
        else
        {
            Item("휴일로 지정...", () =>
            {
                if (InputDialog.Ask("휴일로 지정", $"{date:yyyy년 M월 d일}", "휴일") is { } name)
                { _holidays.SetCustom(date, name); Render(); }
            });
        }

        if (official != null)
        {
            if (disabled)
                Item($"공휴일 다시 표시  ({official})", () => { _holidays.SetDisabled(date, false); Render(); });
            else
                Item($"이 공휴일 표시 안 함  ({official})", () => { _holidays.SetDisabled(date, true); Render(); });
        }

        menu.Items.Add(new Separator());
        if (_holidays.IsDayOff(date))
            Item("휴무 해제", () => { _holidays.SetDayOff(date, false); Render(); });
        else
            Item("휴무로 지정 (칸이 회색으로)", () => { _holidays.SetDayOff(date, true); Render(); });

        menu.PlacementTarget = cell;
        menu.IsOpen = true;
    }

    // ───────────── 메모 편집 ─────────────

    private void BeginEdit(DateTime date)
    {
        CommitEdit(); // 다른 칸을 편집 중이었다면 저장(이때 달력이 다시 그려진다)

        // 다시 그려졌을 수 있으니 현재 칸을 새로 찾는다
        var cell = DayGrid.Children.OfType<Border>().FirstOrDefault(b => (DateTime)b.Tag == date);
        if (cell?.Child is not Grid grid) return;
        var memo = grid.Children.OfType<TextBlock>().First(t => Grid.GetRow(t) == 1);

        // 바탕화면 창은 평소 비활성이라 먼저 활성화해야 키 입력이 들어간다.
        // 활성화 도중 포커스가 오가며 이벤트가 끼어들 수 있어서 편집창을 만들기 전에 한다.
        Activate();

        _editingDate = date;
        var editor = new TextBox
        {
            Text = _memos.Get(date),
            AcceptsReturn = true, // Shift+Enter 줄바꿈용. 그냥 Enter는 아래에서 가로채 저장
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontSize = _settings.MemoFontSize,
            Foreground = _textBrush,
            CaretBrush = _accentBrush,
            Background = Solid(AppSettings.ParseColor(_settings.CellColor, Colors.White)),
            BorderBrush = _accentBrush,
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(2),
            Margin = new Thickness(0, 2, 0, 0),
        };
        _editor = editor;

        // 이벤트는 '지금 편집 중인 그 편집창'일 때만 처리한다(이미 닫힌 편집창의 늦은 이벤트 무시)
        editor.PreviewKeyDown += (_, e) =>
        {
            if (_editor != editor) return;

            if (e.Key == Key.Escape)
            {
                CancelEdit();
                e.Handled = true;
                return;
            }

            // 한글 입력 중 Enter는 IME가 먼저 받아 Key.ImeProcessed로 온다
            bool isEnter = e.Key == Key.Enter || (e.Key == Key.ImeProcessed && e.ImeProcessedKey == Key.Enter);
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (isEnter && !shift)
            {
                e.Handled = true;
                // 조합 중이던 마지막 글자가 Text에 들어간 뒤에 저장하도록 한 박자 늦춘다
                Dispatcher.BeginInvoke(() => { if (_editor == editor) CommitEdit(); }, DispatcherPriority.Background);
            }
        };
        editor.LostKeyboardFocus += (_, _) =>
        {
            if (_editor == editor && !editor.IsKeyboardFocusWithin) CommitEdit();
        };

        memo.Visibility = Visibility.Collapsed;
        Grid.SetRow(editor, 1);
        grid.Children.Add(editor);

        // 활성화 처리가 끝난 뒤에 포커스를 준다
        Dispatcher.BeginInvoke(() =>
        {
            if (_editor != editor) return;
            editor.Focus();
            editor.CaretIndex = editor.Text.Length;
        }, DispatcherPriority.Input);
    }

    private void CommitEdit()
    {
        if (_editor == null) return;
        var editor = _editor;
        _editor = null; // 재진입 방지(LostKeyboardFocus가 다시 부를 수 있음)
        _memos.Set(_editingDate, editor.Text);
        Render();
    }

    private void CancelEdit()
    {
        if (_editor == null) return;
        _editor = null;
        Render();
    }

    // ───────────── 이벤트 ─────────────

    private void Prev_Click(object sender, RoutedEventArgs e) { _month = _month.AddMonths(-1); Render(); }
    private void Next_Click(object sender, RoutedEventArgs e) { _month = _month.AddMonths(1); Render(); }

    private void Today_Click(object sender, RoutedEventArgs e)
    {
        _month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Render();
    }

    private void DayGrid_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_editor != null) return; // 메모 편집 중엔 스크롤을 편집창에 양보
        _month = _month.AddMonths(e.Delta > 0 ? -1 : 1);
        Render();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_settings.LockPosition && e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    // ───────────── 칸 크기 (설정 창의 슬라이더용) ─────────────

    private const double CellMargin = 3; // CreateCell의 Margin

    /// <summary>창 크기가 바뀌어 칸 크기가 달라졌을 때(설정 창 슬라이더 갱신용)</summary>
    public event Action? CellSizeChanged;

    /// <summary>지금 보이는 날짜 칸 하나의 크기(여백 제외)</summary>
    public Size CellSize => new(
        Math.Max(0, DayGrid.ActualWidth / 7 - CellMargin * 2),
        Math.Max(0, DayGrid.ActualHeight / 6 - CellMargin * 2));

    /// <summary>칸 하나가 이 크기가 되도록 창 크기를 바꾼다. 화면보다 크게는 안 한다.</summary>
    public void SetCellSize(double? width, double? height)
    {
        UpdateLayout();
        var work = ScreenArea.WorkAreaOf(this); // 달력이 놓인 모니터의 작업 영역
        if (width is { } w)
        {
            double chrome = ActualWidth - DayGrid.ActualWidth; // 칸 말고 나머지(테두리·여백)
            Width = Math.Clamp(chrome + (w + CellMargin * 2) * 7, MinWidth, Math.Max(MinWidth, work.Width));
        }
        if (height is { } h)
        {
            double chrome = ActualHeight - DayGrid.ActualHeight; // 머리글·요일 줄 등
            Height = Math.Clamp(chrome + (h + CellMargin * 2) * 6, MinHeight, Math.Max(MinHeight, work.Height));
        }

        // 창은 왼쪽 위를 기준으로 커지므로, 화면 오른쪽·아래로 넘치면 그만큼 왼쪽·위로 당긴다
        if (Left + Width > work.Right) Left = Math.Max(work.Left, work.Right - Width);
        if (Top + Height > work.Bottom) Top = Math.Max(work.Top, work.Bottom - Height);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        CommitEdit();
        if (_settingsWindow is { IsLoaded: true })
        {
            if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(_settings, this);
        _settingsWindow.Closed += (_, _) => { _settingsWindow = null; MemoryTrim.Schedule(); };
        _settingsWindow.Show();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        System.IO.Directory.CreateDirectory(Storage.Folder);
        Process.Start(new ProcessStartInfo("explorer.exe", Storage.Folder) { UseShellExecute = true });
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        CommitEdit();
        SaveBounds();
        _settings.SaveNow();
        _settingsWindow?.Close();
        base.OnClosing(e);
    }

    // ───────────── 창 위치 저장/복원 ─────────────

    private void LoadBounds()
    {
        var s = Storage.Load<WindowSettings>(BoundsFile);
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                              SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

        if (s != null && s.Width > 0 && s.Height > 0 &&
            screen.IntersectsWith(new Rect(s.Left, s.Top, s.Width, s.Height)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = s.Left; Top = s.Top; Width = s.Width; Height = s.Height;
            return;
        }

        // 처음 실행: 주 모니터 작업 영역 오른쪽에 배치
        var work = SystemParameters.WorkArea;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = Math.Min(Width, work.Width - 40);
        Height = Math.Min(Height, work.Height - 40);
        Left = work.Right - Width - 20;
        Top = work.Top + 20;
    }

    private void SaveBounds()
    {
        if (WindowState != WindowState.Normal) return;
        Storage.Save(BoundsFile, new WindowSettings { Left = Left, Top = Top, Width = Width, Height = Height });
    }

    // ───────────── 색 도우미 ─────────────

    /// <summary>opacity는 색 자체의 알파에 곱해진다(#AARRGGBB로 지정한 색도 존중).</summary>
    private static SolidColorBrush Solid(Color c, double opacity = 1.0)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(c.A * opacity), c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }

    private static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        255,
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));

    private static bool IsLight(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 170;

    /// <summary>바탕색 위에 작은 하트가 64px 간격으로 반복되는 무늬</summary>
    private static Brush HeartPattern(Color bg, double opacity, Color heart)
    {
        var geometry = Geometry.Parse(
            "M12 21.35l-1.45-1.32C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09" +
            "C13.09 3.81 14.76 3 16.5 3 19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54L12 21.35z").CloneCurrentValue();
        geometry.Transform = new MatrixTransform(0.75, 0, 0, 0.75, 23, 23);

        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Solid(bg, opacity), null, new RectangleGeometry(new Rect(0, 0, 64, 64))));
        group.Children.Add(new GeometryDrawing(Solid(heart, 0.8 * opacity), null, geometry));

        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 64, 64),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 64, 64),
            ViewboxUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.Fill,
        };
        brush.Freeze();
        return brush;
    }
}
