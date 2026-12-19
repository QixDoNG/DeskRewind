[CmdletBinding()]
param([switch]$Test, [switch]$Preview)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$bin = Join-Path $root 'build'
$release = Join-Path $bin 'DeskRewind'
[void][IO.Directory]::CreateDirectory($release)
$common = @('/nologo','/langversion:5','/codepage:65001','/optimize+','/warn:4','/warnaserror+','/platform:anycpu','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll')
$icoBuilder = Join-Path $bin 'ExportIcon.exe'
$ico = Join-Path $bin 'DeskRewind.ico'
$exe = Join-Path $release 'DeskRewind.exe'
$manifest = Join-Path $root 'src\app.manifest'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -File -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
& $compiler @common "/out:$icoBuilder" (Join-Path $root 'tools\ExportIcon.cs') (Join-Path $root 'src\StudioArt.cs')
if ($LASTEXITCODE) { throw 'Icon compilation failed.' }
& $icoBuilder $ico
if ($LASTEXITCODE) { throw 'Icon generation failed.' }
$license = Join-Path $root 'third_party\AppSwitcherBar\LICENSE'
$notice = Join-Path $root 'third_party\AppSwitcherBar\NOTICE.md'
$ours = Join-Path $root 'LICENSE'
& $compiler @common /target:winexe "/out:$exe" "/win32icon:$ico" "/win32manifest:$manifest" "/resource:$license,AppSwitcherBar.LICENSE" "/resource:$notice,AppSwitcherBar.NOTICE" "/resource:$ours,DeskRewind.LICENSE" @sources
if ($LASTEXITCODE) { throw 'Application compilation failed.' }
Copy-Item -LiteralPath $license -Destination (Join-Path $release 'AppSwitcherBar.LICENSE.txt')
Copy-Item -LiteralPath $notice -Destination (Join-Path $release 'AppSwitcherBar.NOTICE.md')
Copy-Item -LiteralPath $ours -Destination (Join-Path $release 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $root 'QUICKSTART.md') -Destination $release
if ($Preview) {
    $image = Join-Path $bin ('preview-' + [guid]::NewGuid().ToString('N') + '.png')
    $job = Start-Process -FilePath $exe -ArgumentList @('--render-demo', ('"' + $image + '"')) -WindowStyle Hidden -Wait -PassThru
    if ($job.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $image)) {throw 'Preview failed.'}
    Copy-Item -LiteralPath $image -Destination (Join-Path $bin 'preview.png') -Force
    Remove-Item -LiteralPath $image
}
if ($Test) {
    $suite=Join-Path $bin 'DeskRewind.Tests.exe'
    & $compiler @common /target:exe /main:DeskRewind.Tests "/out:$suite" @sources (Join-Path $root 'tests\Tests.cs') (Join-Path $root 'tests\NoticeFeedTests.cs')
    if ($LASTEXITCODE) {throw 'Test compilation failed.'}
    & $suite
    if ($LASTEXITCODE) {throw 'Tests failed.'}
}
Write-Output "Built $exe"
