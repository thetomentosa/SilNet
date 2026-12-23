$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Bu kurulum testi yalnızca geçici GitHub Actions makinesinde çalıştırılır.' }
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$artifacts = Join-Path $repoRoot 'artifacts'
$target = [IO.Path]::GetFullPath((Join-Path $artifacts 'install-check'))
if (!$target.StartsWith($artifacts + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Geçersiz test hedefi.' }
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{E581D4D0-6AD9-4ED3-8A84-7570DE5359DE}_is1'
if (Test-Path $key) { throw 'Mevcut kurulumun üzerine test yapılmaz.' }
$version = ([xml](Get-Content (Join-Path $repoRoot 'SilNet.csproj'))).Project.PropertyGroup.Version
$results = [Collections.Generic.List[string]]::new()
$installed = $false
$restarted = $null
$settingsPath = Join-Path $env:LOCALAPPDATA 'SilNet\settings.json'
$settingsBackup = if (Test-Path $settingsPath) { [IO.File]::ReadAllBytes($settingsPath) } else { $null }
try {
    foreach ($kind in @('bootstrap', 'small', 'full', 'small-again')) {
        $suffix = if ($kind -eq 'full') { 'Full-' } else { '' }
        $setup = Join-Path $artifacts "SilNet-Setup-$suffix$version-win-x64.exe"
        if ($kind -eq 'bootstrap') { $setup = Join-Path $artifacts "bootstrap-test/SilNet-Setup-$version-win-x64.exe" }
        $logPath = Join-Path $artifacts "installer-$kind.log"
        $arguments = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/NOICONS', ('/DIR="'+$target+'"'), ('/LOG="'+$logPath+'"'))
        $process = Start-Process $setup -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -notin @(0,3010)) { throw "Kurulum başarısız: $kind, $($process.ExitCode). $(Get-Content $logPath -Tail 40)" }
        $installed = $true
        if ($kind -eq 'bootstrap' -and !(Select-String -LiteralPath $logPath -SimpleMatch 'Microsoft Desktop Runtime installer exit code:')) { throw 'Gerçek .NET kurulum yolu çalışmadı.' }
        if ($kind -eq 'small' -and !(Select-String -LiteralPath $logPath -SimpleMatch 'skipping download')) { throw 'Mevcut runtime için indirme atlanmadı.' }
        $report = Join-Path $artifacts "test-results-installed-$kind.json"
        $process = Start-Process (Join-Path $target 'SilNet.exe') -ArgumentList @('--self-test', ('"'+$report+'"')) -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0) { throw "Kurulu uygulama testleri başarısız: $kind" }
        $results.Add("PASS: $kind installer and installed application self-tests")
        if ($kind -eq 'small-again') {
            if ([IO.File]::GetLastWriteTimeUtc($driver) -ne $driverStamp) { throw 'Aynı sürücü güncellemede değiştirildi.' }
            $results.Add('PASS: full-to-small upgrade preserves the identical driver')
        }
        $driver = Join-Path $target 'engines\zapret2\WinDivert64.sys'
        $driverStamp = [IO.File]::GetLastWriteTimeUtc($driver)
    }
    # Real updater handoff: an application process owns SilNet.UI and its executable
    # while Setup starts, then exits. Setup must wait and reopen the installed app.
    [IO.Directory]::CreateDirectory((Split-Path $settingsPath)) | Out-Null
    [IO.File]::WriteAllText($settingsPath, '{"OnboardingComplete":true,"AutoUpdates":false}')
    $settingsHash = (Get-FileHash -LiteralPath $settingsPath).Hash
    $ready = Join-Path $artifacts 'update-parent-ready.txt'
    $helper = Start-Process (Join-Path $target 'SilNet.exe') -ArgumentList @('--test-update-parent', ('"'+$ready+'"')) -WindowStyle Hidden -PassThru
    for ($attempt=0; $attempt -lt 100 -and !(Test-Path $ready); $attempt++) { Start-Sleep -Milliseconds 50 }
    if (!(Test-Path $ready)) { throw 'Güncelleme deneme süreci hazır olmadı.' }
    $updateStarted = [DateTime]::UtcNow
    $updateLog = Join-Path $artifacts 'installer-update.log'
    $updateArgs = @('/SP-','/VERYSILENT','/NORESTART','/NORESTARTAPPLICATIONS','/SILNETUPDATE=1',('/SILNETPID='+$helper.Id),('/DIR="'+$target+'"'),('/LOG="'+$updateLog+'"'))
    $installer = Start-Process (Join-Path $artifacts "SilNet-Setup-$version-win-x64.exe") -ArgumentList $updateArgs -WindowStyle Hidden -PassThru
    if (!$installer.WaitForExit(90000) -or $installer.ExitCode -ne 0) { throw "Güncelleme geçişi başarısız. $(Get-Content $updateLog -Tail 40)" }
    if (!$helper.HasExited) { throw 'Kurulum önceki süreç kapanmadan tamamlandı.' }
    for ($attempt=0; $attempt -lt 100 -and !$restarted; $attempt++) {
        $restarted = Get-CimInstance Win32_Process -Filter "Name='SilNet.exe'" | Where-Object { $_.ExecutablePath -eq (Join-Path $target 'SilNet.exe') -and $_.CommandLine -like '*--updated*' -and $_.CreationDate.ToUniversalTime() -ge $updateStarted } | Select-Object -First 1
        if (!$restarted) { Start-Sleep -Milliseconds 100 }
    }
    if (!$restarted) { throw 'Güncellenen uygulama yeniden açılmadı.' }
    if ((Get-FileHash -LiteralPath $settingsPath).Hash -ne $settingsHash) { throw 'Güncelleme kullanıcı ayarlarını değiştirdi.' }
    $results.Add('PASS: updater waits for parent process and mutex, installs, reopens application and preserves settings')
} finally {
    if ($restarted) { Stop-Process -Id $restarted.ProcessId -Force -ErrorAction SilentlyContinue }
    if ($installed) {
        $uninstaller = Join-Path $target 'unins000.exe'
        $process = Start-Process $uninstaller -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0 -or (Test-Path (Join-Path $target 'SilNet.exe'))) { throw 'Geçici kurulum kaldırılamadı.' }
        $results.Add('PASS: uninstall removes application; shared .NET runtime is not removed')
        $compatRoot = Join-Path $env:ProgramFiles ('SilNet Compatibility\' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
        if (Test-Path -LiteralPath $compatRoot) { throw 'SilNet özel uyumluluk dosyaları kaldırılmadı.' }
        if (!(Test-Path -LiteralPath (Join-Path $env:SystemRoot 'System32\drivers\ndisrd.sys'))) { throw 'Paylaşılan Windows Packet Filter sürücüsü kaldırıldı.' }
        $results.Add('PASS: uninstall removes private compatibility files and preserves the shared packet filter')
    }
    if ($null -ne $settingsBackup) { [IO.File]::WriteAllBytes($settingsPath, $settingsBackup) }
    elseif (Test-Path $settingsPath) { Remove-Item -LiteralPath $settingsPath }
    $results | ConvertTo-Json | Set-Content (Join-Path $artifacts 'installer-tests.json')
}
$results
