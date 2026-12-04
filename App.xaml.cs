using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskCalendar;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private DispatcherTimer? _updateTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 이미 실행 중이면 두 번째 실행은 바로 종료
        var mutexName = Storage.IsCustomFolder
            // string.GetHashCode()는 실행할 때마다 값이 달라서 쓸 수 없다 → 폴더 경로로 고정된 이름을 만든다
            ? "DeskCalendar.SingleInstance." + Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Storage.Folder.ToLowerInvariant())), 0, 8)
            : "DeskCalendar.SingleInstance";
        _singleInstance = new Mutex(true, mutexName, out bool isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        // 예상 못 한 오류가 나도 하루 종일 켜 두는 앱이 꺼지지 않게: 로그만 남기고 계속 실행
        DispatcherUnhandledException += (_, args) =>
        {
            try
            {
                System.IO.Directory.CreateDirectory(Storage.Folder);
                System.IO.File.AppendAllText(System.IO.Path.Combine(Storage.Folder, "error.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {args.Exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch { /* 로그 쓰기 실패는 무시 */ }

            // 달력 창이 뜨기도 전에 난 오류면 계속 실행해도 의미가 없다(창 없는 프로세스만 남음) → 종료
            if (MainWindow is not { IsLoaded: true })
            {
                args.Handled = true;
                Shutdown(1);
                return;
            }
            args.Handled = true;
        };

        // GPU(Direct3D) 렌더링을 끄고 CPU로 그린다.
        // 화면이 거의 안 바뀌는 달력이라 CPU 부담은 미미하고,
        // 그래픽 드라이버를 메모리에 올리지 않아 실사용 메모리가 약 40MB 줄어든다(측정: 82MB → 38MB).
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        if (Updater.IsInstalled)
        {
            AutoStart.FixStalePath();
            // 달력이 먼저 뜬 뒤, 몇 초 있다가 조용히 업데이트 확인
            Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
                await Updater.CheckAsync();
                MemoryTrim.Schedule();
            });

            // 며칠씩 켜 두는 앱이라 시작할 때만 확인하면 새 버전을 한참 못 받는다 → 6시간마다 다시 확인
            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            _updateTimer.Tick += async (_, _) =>
            {
                await Updater.CheckAsync();
                MemoryTrim.Schedule();
            };
            _updateTimer.Start();
        }

        MemoryTrim.Schedule();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}

/// <summary>
/// 쉬고 있을 때 당장 안 쓰는 메모리 페이지를 RAM에서 내려놓는다.
/// 다시 필요하면 Windows가 자동으로 불러오므로(첫 클릭이 아주 살짝 느려질 수 있음) 동작에는 영향이 없다.
/// </summary>
internal static class MemoryTrim
{
    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);

    private static DispatcherTimer? _timer;

    /// <summary>몇 초 동안 조용하면 한 번 정리한다. 여러 번 불러도 마지막 호출 기준으로 한 번만 실행.</summary>
    public static void Schedule()
    {
        _timer ??= CreateTimer();
        _timer.Stop();
        _timer.Start();
    }

    private static DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, -1, -1);
        };
        return timer;
    }
}
