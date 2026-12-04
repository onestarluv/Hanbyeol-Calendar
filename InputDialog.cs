using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskCalendar;

/// <summary>글자 하나를 입력받는 작은 창 (휴일 이름 등). 취소하면 null.</summary>
public sealed class InputDialog : Window
{
    private readonly TextBox _box;

    private InputDialog(string title, string message, string initial)
    {
        var s = AppSettings.Current;
        var accent = new SolidColorBrush(AppSettings.ParseColor(s.AccentColor, Color.FromRgb(0xD6, 0x33, 0x6C)));
        var line = new SolidColorBrush(AppSettings.ParseColor(s.BorderColor, Color.FromRgb(0xFF, 0xBF, 0xD6)));
        var ink = new SolidColorBrush(Color.FromRgb(0x5C, 0x23, 0x40));

        Title = title;
        Width = 340;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true; // 달력은 항상 맨 아래라, 이 창이 다른 창 뒤에 숨지 않게
        ShowInTaskbar = false;
        FontFamily = AppFonts.Create(AppSettings.DefaultBodyFont);
        FontSize = 14;
        Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF4, 0xF8));

        _box = new TextBox
        {
            Text = initial,
            Padding = new Thickness(6, 5, 6, 5),
            BorderBrush = line,
            BorderThickness = new Thickness(2),
            Foreground = ink,
            Margin = new Thickness(0, 8, 0, 14),
        };
        _box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Ok(); };

        var ok = new Button { Content = "확인", Width = 80, Height = 32, IsDefault = true, Background = accent, Foreground = Brushes.White, BorderBrush = accent, FontWeight = FontWeights.Bold };
        ok.Click += (_, _) => Ok();
        var cancel = new Button { Content = "취소", Width = 80, Height = 32, IsCancel = true, Margin = new Thickness(8, 0, 0, 0), Background = Brushes.White, Foreground = accent, BorderBrush = line };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var root = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
        root.Children.Add(new TextBlock { Text = message, Foreground = ink, FontWeight = FontWeights.SemiBold });
        root.Children.Add(_box);
        root.Children.Add(buttons);
        Content = root;

        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    private void Ok()
    {
        DialogResult = true;
    }

    public static string? Ask(string title, string message, string initial)
    {
        var dlg = new InputDialog(title, message, initial);
        return dlg.ShowDialog() == true ? dlg._box.Text : null;
    }
}
