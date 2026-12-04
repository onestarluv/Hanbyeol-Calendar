using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskCalendar;

/// <summary>
/// 색 선택 칸: [미리보기 버튼] [#RRGGBB 입력칸]. 미리보기를 누르면 팔레트가 열린다.
/// Hex 속성은 양방향 바인딩된다.
/// </summary>
public sealed class ColorField : StackPanel
{
    public static readonly DependencyProperty HexProperty = DependencyProperty.Register(
        nameof(Hex), typeof(string), typeof(ColorField),
        new FrameworkPropertyMetadata("#FFFFFF", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((ColorField)d).SyncFromHex()));

    public string Hex
    {
        get => (string)GetValue(HexProperty);
        set => SetValue(HexProperty, value);
    }

    private static readonly string[] Palette =
    [
        "#FFFFFF", "#E0E0E0", "#9E9E9E", "#616161", "#303030", "#1E1E1E", "#101820", "#000000",
        "#FF8080", "#F44336", "#D93025", "#E91E63", "#FF6FA5", "#9C27B0", "#673AB7", "#3F51B5",
        "#2F6FEB", "#4C8DFF", "#80B4FF", "#03A9F4", "#00BCD4", "#009688", "#5BD68A", "#4CAF50",
        "#8BC34A", "#CDDC39", "#FFEB3B", "#FFC107", "#FF9800", "#FF5722", "#795548", "#0B1E3F",
    ];

    private readonly Border _preview;
    private readonly TextBox _text;
    private readonly Popup _popup;

    public ColorField()
    {
        Orientation = Orientation.Horizontal;

        _preview = new Border
        {
            Width = 30,
            Height = 22,
            CornerRadius = new CornerRadius(4),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99)),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "눌러서 색 고르기",
        };
        _preview.MouseLeftButtonUp += (_, _) => _popup!.IsOpen = !_popup.IsOpen;

        _text = new TextBox
        {
            Width = 80,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Consolas"),
        };
        _text.LostKeyboardFocus += (_, _) => CommitText();
        _text.KeyDown += (_, e) => { if (e.Key == Key.Enter) CommitText(); };

        var grid = new UniformGrid { Columns = 8, Margin = new Thickness(6) };
        foreach (var hex in Palette)
        {
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = hex,
            };
            swatch.MouseLeftButtonUp += (_, _) => { Hex = hex; _popup!.IsOpen = false; };
            grid.Children.Add(swatch);
        }

        _popup = new Popup
        {
            PlacementTarget = _preview,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Child = grid,
            },
        };

        Children.Add(_preview);
        Children.Add(_text);
        Children.Add(_popup);
        SyncFromHex();
    }

    private void SyncFromHex()
    {
        _text.Text = Hex;
        _preview.Background = new SolidColorBrush(AppSettings.ParseColor(Hex, Colors.Transparent));
    }

    private void CommitText()
    {
        var t = _text.Text.Trim();
        if (t.Length > 0 && t[0] != '#') t = "#" + t;
        if (AppSettings.IsValidColor(t)) Hex = t.ToUpperInvariant();
        else _text.Text = Hex; // 잘못 입력하면 원래 값으로
    }
}
