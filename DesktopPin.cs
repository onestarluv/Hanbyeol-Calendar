using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DeskCalendar;

/// <summary>
/// 창을 바탕화면에 붙여 둔다.
/// - 소유자를 바탕화면(Progman)으로 지정 → Win+D(바탕화면 보기)에도 사라지지 않음
/// - 항상 Z순서 맨 아래 → 다른 프로그램 창을 가리지 않음
/// - 도구 창 스타일 → 작업 표시줄/Alt+Tab에 안 보임
/// </summary>
internal static class DesktopPin
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080;
    private const long WS_EX_APPWINDOW = 0x00040000;

    private const int WM_WINDOWPOSCHANGING = 0x0046;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HWND_BOTTOM = new(1);

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS
    {
        public IntPtr hwnd;
        public IntPtr hwndInsertAfter;
        public int x, y, cx, cy;
        public uint flags;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? className, string? windowName);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    // 탐색기(explorer.exe)가 다시 시작되면 모든 창에 이 메시지가 온다
    private static readonly uint TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

    /// <summary>창 핸들이 만들어진 뒤(SourceInitialized) 호출해야 한다.</summary>
    public static void Pin(Window window)
    {
        var helper = new WindowInteropHelper(window);
        AttachToDesktop(helper);

        var hwnd = helper.Handle;

        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        ex = (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));

        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        HwndSource.FromHwnd(hwnd)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            // 탐색기가 재시작되면 예전 바탕화면 창이 사라져 고정이 풀리므로, 새 바탕화면 창에 다시 붙인다
            if (TaskbarCreated != 0 && (uint)msg == TaskbarCreated) Reattach(window);
            return IntPtr.Zero;
        });
        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
    }

    /// <summary>창의 소유자를 바탕화면(Progman)으로 지정한다. 바탕화면 창을 못 찾으면 false.</summary>
    private static bool AttachToDesktop(WindowInteropHelper helper)
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return false;
        helper.Owner = progman;
        return true;
    }

    /// <summary>새 바탕화면 창이 만들어질 때까지 1초 간격으로 최대 30번 시도한다.</summary>
    private static void Reattach(Window window)
    {
        int tries = 0;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            var helper = new WindowInteropHelper(window);
            if (helper.Handle == IntPtr.Zero || ++tries > 30) { timer.Stop(); return; }
            if (!AttachToDesktop(helper)) return;
            timer.Stop();
            SetWindowPos(helper.Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
        };
        timer.Start();
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_WINDOWPOSCHANGING)
        {
            // 어떤 이유로 Z순서가 바뀌려 해도(클릭, 활성화 등) 항상 맨 아래로 고정
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            pos.hwndInsertAfter = HWND_BOTTOM;
            pos.flags &= ~SWP_NOZORDER;
            Marshal.StructureToPtr(pos, lParam, false);
        }
        return IntPtr.Zero;
    }
}

/// <summary>창이 놓인 모니터의 작업 영역(작업 표시줄 제외)을 WPF 좌표로 구한다.</summary>
internal static class ScreenArea
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    public static Rect WorkAreaOf(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        var target = PresentationSource.FromVisual(window)?.CompositionTarget;
        if (hwnd == IntPtr.Zero || target is null) return SystemParameters.WorkArea;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref info)) return SystemParameters.WorkArea;

        // 화면 픽셀 → WPF 단위(배율 반영)
        var topLeft = target.TransformFromDevice.Transform(new Point(info.rcWork.Left, info.rcWork.Top));
        var bottomRight = target.TransformFromDevice.Transform(new Point(info.rcWork.Right, info.rcWork.Bottom));
        return new Rect(topLeft, bottomRight);
    }
}
