[CmdletBinding()]
param()

# Only the test executable's launcher runs on the caller's desktop. It is a
# console-less process. All windows and WindowBridge calls run in its isolated
# worker on a newly created, non-input desktop.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\src') -File -Filter '*.cs' | ForEach-Object { $_.FullName })
$suite = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'WindowIntegration.cs')).ProviderPath
$scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('DeskRewindTest_' + [Guid]::NewGuid().ToString('N'))
$null = [System.IO.Directory]::CreateDirectory($scratch)
$binary = Join-Path $scratch 'DeskRewindFixture.exe'
$report = Join-Path $scratch 'result.txt'
$launcher = $null
try {
    & $compiler /nologo /target:exe /platform:anycpu /optimize+ /langversion:5 /codepage:65001 /define:ISOLATED_UI /main:DeskRewind.WindowIntegration "/out:$binary" /r:System.Drawing.dll /r:System.Windows.Forms.dll @sources $suite
    if ($LASTEXITCODE -ne 0) { throw "Test build failed: $LASTEXITCODE" }
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $binary
    $info.WorkingDirectory = $scratch
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $launcher = [Diagnostics.Process]::Start($info)
    $output = $launcher.StandardOutput.ReadToEnd()
    $errors = $launcher.StandardError.ReadToEnd()
    $launcher.WaitForExit()
    if ($output) { Write-Output $output.TrimEnd() }
    if ($launcher.ExitCode -ne 0) { throw "Isolated test exited with $($launcher.ExitCode). $errors" }
} finally {
    if ($null -ne $launcher) { $launcher.Dispose() }
    foreach ($file in @($binary, $report)) {
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            Remove-Item -LiteralPath $file -Force
        }
    }
    # Only remove our unique directory when it is empty. Never recurse.
    if ([System.IO.Directory]::Exists($scratch) -and [System.IO.Directory]::GetFileSystemEntries($scratch).Length -eq 0) {
        [System.IO.Directory]::Delete($scratch, $false)
    }
}
