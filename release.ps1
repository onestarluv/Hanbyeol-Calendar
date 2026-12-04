<#
  Hanbyeol Calendar 릴리스 스크립트

  사용법 (DeskCalendar 폴더에서):
    .\release.ps1 -Version 1.0.1 -Notes "휴무 표시 개선"
    .\release.ps1 -Version 1.0.1 -LocalOnly      # GitHub에 올리지 않고 Releases 폴더에 설치 파일만 만들기

  하는 일:
    1) 앱을 빌드(publish)
    2) GitHub에 올라간 이전 버전을 받아 와서(차등 업데이트용) Velopack으로 패키징
    3) csproj의 <Version>을 올린 릴리스 커밋을 만들어 푸시
    4) GitHub Releases에 업로드(태그는 그 릴리스 커밋에 붙음) → 설치된 앱들이 자동으로 받아 감

  필요한 것: git, GitHub CLI(gh) 로그인(또는 GITHUB_TOKEN 환경 변수)
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = "",
    [switch]$LocalOnly
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root

$PackId = 'HanbyeolCalendar'
$PackTitle = 'Hanbyeol Calendar'
$Publisher = 'onestarluv'   # 설치된 앱 목록의 '게시자'
$MainExe = 'DeskCalendar.exe'
$Framework = 'net10.0-x64-desktop'   # 사용자 PC에 .NET 데스크톱 런타임이 없으면 설치 파일이 같이 설치해 줌

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "버전은 1.2.3 형식이어야 해요: $Version" }

# SDK가 들어 있는 dotnet 찾기 (PATH의 dotnet은 런타임만 있을 수 있음)
$candidates = @((Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe')) +
    @(Get-Command dotnet -All -ErrorAction SilentlyContinue | ForEach-Object { $_.Source })
$dotnet = $candidates | Where-Object { $_ -and (Test-Path $_) -and (& $_ --list-sdks 2>$null) } | Select-Object -First 1
if (-not $dotnet) { throw ".NET SDK를 찾지 못했어요." }

function Invoke-Checked([string]$what, [scriptblock]$cmd) {
    Write-Host "▶ $what" -ForegroundColor Magenta
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "$what 실패 (exit $LASTEXITCODE)" }
}

# ── GitHub 정보 ──
$repoUrl = $null; $token = $null
if (-not $LocalOnly) {
    $remote = (git config --get remote.origin.url)
    if (-not $remote) { throw "git remote origin이 없어요." }
    $repoUrl = $remote -replace '\.git$', '' -replace '^git@github\.com:', 'https://github.com/'

    # 앱 코드(Updater.cs)가 바라보는 저장소와 같은지 확인 (다르면 설치본이 업데이트를 못 찾음)
    $updater = Get-Content (Join-Path $root 'Updater.cs') -Raw
    if ($updater -notmatch [regex]::Escape("`"$repoUrl`"")) { throw "Updater.cs의 RepoUrl이 $repoUrl 과 달라요. 먼저 고쳐 주세요." }

    # 인증: GITHUB_TOKEN 환경 변수 → gh 로그인 → git push 때 저장된 로그인(Git Credential Manager) 순서로 찾는다
    $token = $env:GITHUB_TOKEN
    if (-not $token -and (Get-Command gh -ErrorAction SilentlyContinue)) { $token = (gh auth token) }
    if (-not $token) {
        # PowerShell에서 git에 바로 파이프하면 입력이 깨져서, LF로 된 임시 파일을 만들어 cmd로 넘긴다
        $req = Join-Path $env:TEMP "hanbyeol-cred-$PID.txt"
        [IO.File]::WriteAllBytes($req, [Text.Encoding]::ASCII.GetBytes("protocol=https`nhost=github.com`n`n"))
        try { $cred = cmd /c "git credential fill < `"$req`"" 2>$null } finally { Remove-Item $req -ErrorAction SilentlyContinue }
        $line = $cred | Where-Object { $_ -like 'password=*' } | Select-Object -First 1
        if ($line) { $token = $line.Substring('password='.Length).Trim() }
    }
    if (-not $token) { throw "GitHub 로그인 정보를 찾지 못했어요. git push를 한 번 해서 로그인하거나 GITHUB_TOKEN을 설정해 주세요." }

    if (git status --porcelain) { throw "커밋하지 않은 변경이 있어요. 먼저 커밋해 주세요." }
}

$publishDir = Join-Path $root 'publish'
$releasesDir = Join-Path $root 'Releases'
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

Invoke-Checked '빌드 (dotnet publish)' {
    & $dotnet publish (Join-Path $root 'DeskCalendar.csproj') -c Release -r win-x64 --self-contained false -p:Version=$Version -o $publishDir --nologo
}

Invoke-Checked 'vpk 도구 준비' { & $dotnet tool restore }

if (-not $LocalOnly) {
    # 이전 버전을 받아 두면 vpk가 차등(delta) 패키지를 만들어 업데이트 용량이 줄어든다. 첫 릴리스면 없어도 됨
    Write-Host "▶ 이전 릴리스 받기 (차등 업데이트용)" -ForegroundColor Magenta
    & $dotnet tool run vpk -- download github --repoUrl $repoUrl --token $token -o $releasesDir
    if ($LASTEXITCODE -ne 0) { Write-Host "  (이전 릴리스 없음 - 첫 릴리스로 진행)" -ForegroundColor DarkGray }
}

$packArgs = @('pack', '-u', $PackId, '-v', $Version, '-p', $publishDir, '-e', $MainExe,
    '--packTitle', $PackTitle, '--packAuthors', $Publisher, '--framework', $Framework, '-o', $releasesDir,
    '-i', (Join-Path $root 'Assets\app.ico'))   # 설치 파일·설치된 앱 목록 아이콘
if ($Notes) {
    $notesFile = Join-Path $env:TEMP "hanbyeol-release-notes.md"
    Set-Content $notesFile $Notes -Encoding UTF8
    $packArgs += @('--releaseNotes', $notesFile)
}
Invoke-Checked '패키징 (vpk pack)' { & $dotnet tool run vpk -- @packArgs }

if ($LocalOnly) {
    Write-Host "`n완료: $releasesDir 에 설치 파일(*-Setup.exe)이 만들어졌어요. (GitHub에는 안 올림)" -ForegroundColor Green
    return
}

# csproj 버전을 올린 '릴리스 커밋'을 먼저 만들어 푸시한다.
# 업로드를 먼저 하면 GitHub가 아직 푸시되지 않은 변경을 모른 채 예전 커밋에 태그를 붙여 버린다.
$csproj = Join-Path $root 'DeskCalendar.csproj'
$text = [IO.File]::ReadAllText($csproj)
$text = [regex]::Replace($text, '<Version>[^<]*</Version>', "<Version>$Version</Version>")
[IO.File]::WriteAllText($csproj, $text, (New-Object Text.UTF8Encoding $false))

# git은 정상 메시지도 stderr로 내보내서, 여기서는 종료 코드로만 성공 여부를 본다
$ErrorActionPreference = 'Continue'
if (git status --porcelain DeskCalendar.csproj) {
    git add DeskCalendar.csproj
    git commit -q -m "Release v$Version" 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "릴리스 커밋을 만들지 못했어요." }
}
git push -q 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { throw "git push에 실패했어요. GitHub에는 아직 아무것도 올리지 않았어요. 푸시 문제를 해결한 뒤 다시 실행해 주세요." }
$commit = (git rev-parse HEAD)
$ErrorActionPreference = 'Stop'

Invoke-Checked 'GitHub Releases 업로드' {
    & $dotnet tool run vpk -- upload github --repoUrl $repoUrl --token $token -o $releasesDir `
        --publish --releaseName "$PackTitle $Version" --tag "v$Version" --targetCommitish $commit
}

$ErrorActionPreference = 'Continue'
git fetch --tags -q 2>&1 | Out-Null

Write-Host "`n완료: v$Version 을 GitHub Releases에 올렸어요. 설치된 앱은 다음 실행 때(또는 6시간 안에) 업데이트를 받아요." -ForegroundColor Green
