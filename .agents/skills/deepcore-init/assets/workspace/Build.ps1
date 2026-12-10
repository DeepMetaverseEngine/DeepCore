param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [switch]$Verify,
    [switch]$VerifyWindow
)
$ErrorActionPreference = 'Stop'
$solution = Join-Path $PSScriptRoot '__Game__SLN/__Game__/__Game__.slnx'
& dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) { throw "Solution build failed ($LASTEXITCODE)." }
if ($Verify) {
    $editor = Join-Path $PSScriptRoot 'Data/GameEditor/bin/__Game__.Win32Editor.dll'
    & dotnet $editor --check-package
    if ($LASTEXITCODE -ne 0) { throw "Editor package check failed ($LASTEXITCODE)." }
    $battle = Join-Path $PSScriptRoot '__Game__SLN/__Game__/__Game__.BattleHost/bin'
    & dotnet (Join-Path $battle "$Configuration/net10.0/__Game__.BattleHost.dll") (Join-Path $PSScriptRoot 'Data/GameEditor/data')
    if ($LASTEXITCODE -ne 0) { throw "Sample battle check failed ($LASTEXITCODE)." }
    $checks = Join-Path $PSScriptRoot '__Game__SLN/__Game__/__Game__.SampleChecks/bin'
    & dotnet (Join-Path $checks "$Configuration/net10.0/__Game__.SampleChecks.dll")
    if ($LASTEXITCODE -ne 0) { throw "Sign-in checks failed ($LASTEXITCODE)." }
}
if ($VerifyWindow) {
    $exe = Join-Path $PSScriptRoot 'Data/GameEditor/bin/__Game__.Win32Editor.exe'
    $process = Start-Process -FilePath $exe -ArgumentList '--check-window' -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(90000)) {
        $process.Kill()
        throw 'Editor did not finish loading within 90 seconds. Check the logs in Data/GameEditor/bin.'
    }
    if ($process.ExitCode -ne 0) { throw "Editor window check failed ($($process.ExitCode))." }
    Write-Output 'PASS: GameEditor main window completed loading.'
}
