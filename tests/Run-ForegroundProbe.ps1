[CmdletBinding(DefaultParameterSetName='Off')]
param(
    [Parameter(ParameterSetName='BuildOnly')][switch]$CompileOnly,
    [Parameter(ParameterSetName='OptIn')][switch]$UserExplicitlyApproved
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not ($CompileOnly -or $UserExplicitlyApproved)) {
    throw 'OFF by default. This test briefly changes foreground focus. Use -CompileOnly for a safe build. Actual testing requires explicit consent for this run and -UserExplicitlyApproved.'
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$sourceFiles = @('..\src\WindowBridge.cs','WindowIntegration.cs','ForegroundProbe.cs') | ForEach-Object {
    (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot $_)).ProviderPath
}
$name = 'DeskRewindProbe_' + [Guid]::NewGuid().ToString('N')
$scratch = Join-Path ([System.IO.Path]::GetTempPath()) $name
$null = [System.IO.Directory]::CreateDirectory($scratch)
$binary = Join-Path $scratch 'DeskRewindProbe.exe'
$launcher = $null
try {
    & $compiler /nologo /target:exe /platform:anycpu /langversion:5 /codepage:65001 /define:USER_APPROVED_PROBE "/out:$binary" /r:System.Drawing.dll /r:System.Windows.Forms.dll @sourceFiles
    if ($LASTEXITCODE -ne 0) { throw "Probe build failed: $LASTEXITCODE" }
    if ($CompileOnly) {
        Write-Output 'PASS foreground probe compiled. No executable was started.'
        return
    }
    if (-not $UserExplicitlyApproved) { throw 'Explicit approval required.' }
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $binary
    $info.WorkingDirectory = $scratch
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    # Valid only in the disposable process tree and this one temporary folder.
    $info.EnvironmentVariables['DESKREWIND_APPROVED_PROBE'] = $name
    $launcher = [Diagnostics.Process]::Start($info)
    $output = $launcher.StandardOutput.ReadToEnd()
    $errors = $launcher.StandardError.ReadToEnd()
    $launcher.WaitForExit()
    if ($output) { Write-Output $output.TrimEnd() }
    if ($launcher.ExitCode -ne 0) { throw "Probe exited with $($launcher.ExitCode). $errors" }
} finally {
    if ($null -ne $launcher) { $launcher.Dispose() }
    foreach ($entry in @('DeskRewindProbe.exe','A.hwnd','B.hwnd','result.txt')) {
        $file = Join-Path $scratch $entry
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            Remove-Item -LiteralPath $file -Force
        }
    }
    if ([System.IO.Directory]::Exists($scratch) -and [System.IO.Directory]::GetFileSystemEntries($scratch).Length -eq 0) {
        [System.IO.Directory]::Delete($scratch, $false)
    }
}
