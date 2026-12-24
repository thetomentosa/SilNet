$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Only disposable CI machines may install the WARP probe.' }
$target = Join-Path $env:ProgramFiles 'Cloudflare\Cloudflare WARP\warp-cli.exe'
if (Test-Path -LiteralPath $target) { throw 'An existing WARP installation must not be changed.' }
$msi = Join-Path $env:RUNNER_TEMP 'Cloudflare-WARP.msi'
Invoke-WebRequest 'https://downloads.cloudflareclient.com/v1/download/windows/version/2026.9.4083.0' -OutFile $msi
if ((Get-FileHash $msi).Hash -ne '886A97433AFFFE0233EA61CFF18D6893EBE1586DF5A67DB5D8075385DB1E2C5E') { throw 'MSI hash mismatch.' }
$signature = Get-AuthenticodeSignature -LiteralPath $msi
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*Cloudflare, Inc.*') { throw 'MSI signature mismatch.' }
$install = Start-Process msiexec.exe -ArgumentList @('/i',('"'+$msi+'"'),'/qn','/norestart') -WindowStyle Hidden -Wait -PassThru
if ($install.ExitCode -notin @(0,3010)) { throw "WARP installer exit $($install.ExitCode)" }
try {
    & $target --version
    & $target tunnel protocol set --help
    & $target tunnel masque-options set --help
    & $target --accept-tos --no-ansi --json status
    & $target --accept-tos --no-ansi --json registration new | Out-Null
    Write-Output "Registration command exit: $LASTEXITCODE"
    & $target --accept-tos --no-ansi --json status
    & $target --accept-tos --no-ansi --json settings list
    & $target --accept-tos --no-ansi --json tunnel protocol set MASQUE | Out-Null
    & $target --accept-tos --no-ansi --json tunnel masque-options set h2-only | Out-Null
    & $target --accept-tos --no-ansi --json settings list
    & $target --accept-tos --no-ansi --json registration organization
} finally {
    & $target --accept-tos registration delete | Out-Null
    $remove = Start-Process msiexec.exe -ArgumentList @('/x',('"'+$msi+'"'),'/qn','/norestart') -WindowStyle Hidden -Wait -PassThru
    if ($remove.ExitCode -notin @(0,3010)) { throw "WARP cleanup exit $($remove.ExitCode)" }
}
exit 0
