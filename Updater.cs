using System.Windows;
using Velopack;
using Velopack.Sources;

namespace DeskCalendar;

/// <summary>
/// 시작할 때와 그 뒤 몇 시간마다 GitHub Releases에서 새 버전을 확인하고, 있으면 받아 둔 뒤 재시작할지 묻는다.
/// 설치본(Setup.exe로 설치)에서만 동작하고, 개발 중 빌드(bin 폴더에서 실행)에서는 아무것도 안 한다.
/// </summary>
internal static class Updater
{
    /// <summary>업데이트를 올리는 GitHub 저장소 (공개 저장소라 토큰 없이 확인 가능)</summary>
    public const string RepoUrl = "https://github.com/onestarluv/Hanbyeol-Calendar";

    private static UpdateManager? _manager;

    /// <summary>확인·다운로드가 진행 중(자동 확인과 '업데이트 확인' 버튼이 겹치지 않게)</summary>
    private static bool _checking;

    /// <summary>받아 둔 새 버전이 프로그램을 끌 때 적용되기로 예약됨('아니요'를 고름) → 다시 묻지 않는다</summary>
    private static bool _applyOnExit;

    private static UpdateManager Manager => _manager ??= new UpdateManager(new GithubSource(RepoUrl, null, false));

    public static bool IsInstalled
    {
        get
        {
            try { return Manager.IsInstalled; }
            catch { return false; }
        }
    }

    /// <summary>설정 창에 보여 줄 버전 문자열</summary>
    public static string VersionText
    {
        get
        {
            try
            {
                return Manager.IsInstalled ? $"버전 {Manager.CurrentVersion}" : "개발 빌드 (설치본이 아니라 자동 업데이트 꺼짐)";
            }
            catch { return "버전 정보 없음"; }
        }
    }

    /// <summary>
    /// 새 버전 확인 → 다운로드 → 재시작 여부 묻기.
    /// 실패해도(인터넷 없음 등) 조용히 넘어간다. 달력 사용에 영향 없게.
    /// </summary>
    public static async Task CheckAsync(bool userInitiated = false)
    {
        if (_checking)
        {
            if (userInitiated) MessageBox.Show("이미 업데이트를 확인하고 있어요. 잠시만 기다려 주세요.", "업데이트");
            return;
        }
        if (_applyOnExit)
        {
            if (userInitiated) MessageBox.Show("새 버전을 이미 받아 뒀어요. 프로그램을 끄면 업데이트돼요.", "업데이트");
            return;
        }

        _checking = true;
        try
        {
            var mgr = Manager;
            if (!mgr.IsInstalled)
            {
                if (userInitiated)
                    MessageBox.Show("설치본에서만 업데이트를 확인할 수 있어요.\n(지금은 개발 빌드로 실행 중이에요)", "업데이트");
                return;
            }

            var info = await mgr.CheckForUpdatesAsync();
            if (info == null)
            {
                if (userInitiated)
                    MessageBox.Show($"최신 버전이에요. ({mgr.CurrentVersion})", "업데이트");
                return;
            }

            await mgr.DownloadUpdatesAsync(info, null, CancellationToken.None);

            var target = info.TargetFullRelease;
            var answer = MessageBox.Show(
                $"새 버전 {target.Version}이(가) 준비됐어요. (지금 {mgr.CurrentVersion})\n\n" +
                "지금 재시작해서 업데이트할까요?\n'아니요'를 누르면 프로그램을 끌 때 업데이트돼요.",
                "Hanbyeol Calendar 업데이트", MessageBoxButton.YesNo, MessageBoxImage.Information,
                MessageBoxResult.Yes, MessageBoxOptions.DefaultDesktopOnly);

            if (answer == MessageBoxResult.Yes)
            {
                Application.Current.MainWindow?.Close(); // 메모·설정 저장
                mgr.ApplyUpdatesAndRestart(target);
            }
            else
            {
                // 프로그램이 꺼지면 조용히 적용, 다시 켜지는 않음
                mgr.WaitExitThenApplyUpdates(target, silent: true, restart: false, Array.Empty<string>());
                _applyOnExit = true;
            }
        }
        catch (Exception ex)
        {
            try
            {
                System.IO.File.AppendAllText(System.IO.Path.Combine(Storage.Folder, "update.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex.Message}{Environment.NewLine}");
            }
            catch { }
            if (userInitiated)
                MessageBox.Show("업데이트를 확인하지 못했어요.\n" + ex.Message, "업데이트");
        }
        finally
        {
            _checking = false;
        }
    }
}
