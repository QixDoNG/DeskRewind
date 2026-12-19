# Build an allowlisted portable ZIP from the exact Studio executable just tested.
[CmdletBinding()]
param(
    [switch]$UseBuilt,
    [string]$OutputDirectory
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path -Parent $PSScriptRoot
if(!$UseBuilt){ & "$root\build-studio.ps1" -Test -Preview }
$build=Join-Path $root 'build'
$binary=Join-Path $build 'Studio\DeskRewind-Studio.exe'
$version=[version]([Diagnostics.FileVersionInfo]::GetVersionInfo($binary).FileVersion)
$short=$version.ToString(3)
$base="DeskRewind-Studio-$short-windows.zip"
if(!$OutputDirectory){$OutputDirectory=Join-Path $root 'release'}
$dir=[IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory)).FullName
$zip=Join-Path $dir $base
$hashFile=$zip+'.sha256'
if((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath $hashFile)){
    throw 'An asset already exists. Choose a new -OutputDirectory to keep the previous build.'
}
# Never package an entire build or user folder.
$files=[ordered]@{
    'DeskRewind-Studio.exe'=$binary
    'START-HERE.txt'="$root\START-HERE.txt"
    'STUDIO.md'="$root\STUDIO.md"
    'THANKS.md'="$root\THANKS.md"
    'SECURITY.md'="$root\SECURITY.md"
    'LICENSE.txt'="$root\LICENSE"
    'third_party/AppSwitcherBar/LICENSE'="$root\third_party\AppSwitcherBar\LICENSE"
    'third_party/AppSwitcherBar/NOTICE.md'="$root\third_party\AppSwitcherBar\NOTICE.md"
}
foreach($name in 'START-HERE.txt','STUDIO.md','SECURITY.md'){
    if(![IO.File]::ReadAllText($files[$name]).Contains("Studio $short")){throw "Version mismatch in $name"}
}
$check=Join-Path $build ('portable-check-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($check)
$trial=Join-Path $check $base
$archive=[IO.Compression.ZipFile]::Open($trial,[IO.Compression.ZipArchiveMode]::Create)
try{
    foreach($name in $files.Keys){
        $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$files[$name],$name,[IO.Compression.CompressionLevel]::Optimal)
    }
}finally{$archive.Dispose()}
# Exercise a fresh install with spaces and non-ASCII characters in its path.
$clean=Join-Path $check ('Studio '+[char]0x9884+[char]0x89c8)
[IO.Compression.ZipFile]::ExtractToDirectory($trial,$clean)
if(@(Get-ChildItem -LiteralPath $clean -Force -File -Recurse).Count -ne $files.Count){throw 'Unexpected package file count'}
foreach($name in $files.Keys){
    $src=(Get-FileHash -LiteralPath $files[$name] -Algorithm SHA256).Hash
    $dst=(Get-FileHash -LiteralPath (Join-Path $clean $name) -Algorithm SHA256).Hash
    if($src -ne $dst){throw "Extracted file differs: $name"}
}
$png=Join-Path $check 'unpacked.png'
$process=Start-Process -FilePath "$clean\DeskRewind-Studio.exe" -ArgumentList @('--render-demo',('"'+$png+'"')) -WorkingDirectory $clean -WindowStyle Hidden -PassThru -Wait
if($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $png)){throw 'Extracted application failed the offline render'}
$preview=Join-Path $build 'studio.png'
if((Get-FileHash -LiteralPath $png).Hash -ne (Get-FileHash -LiteralPath $preview).Hash){throw 'Extracted application rendered a different preview'}
[IO.File]::Copy($trial,$zip,$false)
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($hashFile,"$hash  $base"+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output "PASS $($files.Count) files verified, extracted executable rendered the offline demo."
Write-Output "$hash  $base"
