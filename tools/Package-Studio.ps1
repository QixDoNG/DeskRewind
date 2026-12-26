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
    'LICENSE.txt'="$build\Studio\LICENSE.txt"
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
function Export-OfflinePreview([string]$program,[string]$file,[string]$suffix){

    $process=Start-Process -FilePath $program -ArgumentList @(('--render-demo'+$suffix),('"'+$file+'"')) -WorkingDirectory $clean -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $file)){throw 'Application failed the offline render'}
}
foreach($language in @('', '-en')){
    $png=Join-Path $check "unpacked$language.png"
    Export-OfflinePreview "$clean\DeskRewind-Studio.exe" $png $language
    $preview=Join-Path $build "studio$language.png"
    if((Get-FileHash -LiteralPath $png).Hash -ne (Get-FileHash -LiteralPath $preview).Hash){
        # A first WPF render can differ on a fresh Windows runner. Compare the exact
        # binaries side by side with the same working directory and a warm font cache.
        Write-Output 'Initial PNGs differ. Checking a fresh build/extracted pair under matching conditions.'
        $left=Join-Path $check "build-paired$language.png"
        $right=Join-Path $check "extracted-paired$language.png"
        Export-OfflinePreview $binary $left $language
        Export-OfflinePreview "$clean\DeskRewind-Studio.exe" $right $language
        if((Get-FileHash -LiteralPath $left).Hash -ne (Get-FileHash -LiteralPath $right).Hash){
            # Compare decoded pixels, not optional PNG metadata or compression.
            Add-Type -AssemblyName System.Drawing
            $a=[Drawing.Bitmap]::new($left)
            try{
                $b=[Drawing.Bitmap]::new($right)
                try{
                    if($a.Width -ne $b.Width -or $a.Height -ne $b.Height){throw 'Paired render dimensions differ'}
                    for($y=0;$y -lt $a.Height;$y++){
                        for($x=0;$x -lt $a.Width;$x++){
                            if($a.GetPixel($x,$y).ToArgb() -ne $b.GetPixel($x,$y).ToArgb()){
                                throw "Extracted preview differs at pixel ($x,$y) on the paired render"
                            }
                        }
                    }
                }finally{$b.Dispose()}
            }finally{$a.Dispose()}
        }
        Write-Output 'PASS paired offline previews match.'
    }
}
[IO.File]::Copy($trial,$zip,$false)
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($hashFile,"$hash  $base"+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output "PASS $($files.Count) files verified, extracted executable rendered both offline demos."
Write-Output "$hash  $base"
