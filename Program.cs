using Velopack;

namespace DeskCalendar;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 설치/업데이트/제거 때 Velopack이 이 exe를 특별한 인자로 실행한다.
        // 그 경우 여기서 필요한 처리를 하고 바로 종료되므로 반드시 맨 처음에 둔다.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => AutoStart.Disable())
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
