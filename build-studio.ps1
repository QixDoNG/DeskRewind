[CmdletBinding()]
param([switch]$Test,[switch]$Preview,[switch]$ProbeBuild)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=$PSScriptRoot
$bin=Join-Path $root 'build'
$framework=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
if(-not(Test-Path -LiteralPath "$framework\csc.exe")){$framework=Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'}
$csc=Join-Path $framework 'csc.exe'
$dest=Join-Path $bin 'Studio'
[void][IO.Directory]::CreateDirectory($dest)
$flags=@('/nologo','/codepage:65001','/langversion:5','/optimize+','/warn:4','/warnaserror+','/platform:anycpu',"/lib:$framework\WPF",'/r:PresentationCore.dll','/r:PresentationFramework.dll','/r:WindowsBase.dll','/r:System.Xaml.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$xaml=Join-Path $root 'client\Studio.xaml'
$license=Join-Path $bin 'LICENSE.txt'
[IO.File]::WriteAllText($license,([IO.File]::ReadAllText("$root\LICENSE")+"`n`nGoogle Brotli decoder`n"+[IO.File]::ReadAllText("$root\third_party\Brotli\LICENSE")),[Text.UTF8Encoding]::new($false))
$common=$flags+@('/r:System.Runtime.Serialization.dll','/r:System.IO.Compression.dll',"/resource:$xaml,DeskRewind.Studio.xaml","/resource:$license,DeskRewind.LICENSE")
$art=Join-Path $root 'src\StudioArt.cs'
$files=@(Get-ChildItem -LiteralPath "$root\client" -File -Filter '*.cs'|Sort-Object Name|ForEach-Object {$_.FullName})+@($art)
$files+=@(Get-ChildItem -LiteralPath "$root\third_party\Brotli" -File -Filter '*.cs'|Sort-Object Name|ForEach-Object {$_.FullName})
$ico=Join-Path $bin 'Studio.ico'
& $csc @flags /target:exe "/out:$bin\StudioIcon.exe" "$root\tools\ExportIcon.cs" $art
if($LASTEXITCODE){throw 'Icon compilation failed'}
& "$bin\StudioIcon.exe" $ico
if($LASTEXITCODE){throw 'Icon generation failed'}
$exe=Join-Path $dest 'DeskRewind-Studio.exe'
& $csc @common /target:winexe /main:DeskRewind.Launcher "/out:$exe" "/win32icon:$ico" "/win32manifest:$root\client\app.manifest" @files
if($LASTEXITCODE){throw 'Studio compilation failed'}
Copy-Item -LiteralPath $license -Destination "$dest\LICENSE.txt" -Force
if(Test-Path -LiteralPath "$root\STUDIO.md"){Copy-Item -LiteralPath "$root\STUDIO.md" -Destination $dest -Force}
if($Test -or $ProbeBuild){
    $suite="$bin\Studio.Tests.exe"
    & $csc @common /target:exe /main:DeskRewind.StudioTests "/out:$suite" @files "$root\tests\ReadingTests.cs" "$root\tests\StudioTests.cs" "$root\tests\PasteTests.cs" "$root\tests\QueueTests.cs" "$root\tests\ProjectTests.cs" "$root\tests\WorkLogTests.cs" "$root\tests\ExitReviewTests.cs" "$root\tests\ProgressTests.cs" "$root\tests\SwitchDemo.cs" "$root\tests\LanguageTests.cs" "$root\tests\CloudReaderTests.cs" "$root\tests\CloudDecoderTests.cs" "$root\tests\CloudTests.cs"
    if($LASTEXITCODE){throw 'Studio test compilation failed'}
}
if($Test){
    & $suite
    if($LASTEXITCODE){throw 'Studio test failed'}
    $pipeTest="$bin\PipeTests.exe"
    & $csc @flags /target:winexe /main:DeskRewind.PipeTests "/out:$pipeTest" "$root\tests\PipeTests.cs" "$root\client\Pipe.cs"
    if($LASTEXITCODE){throw 'Pipe test compilation failed'}
    $job=Start-Process -FilePath $pipeTest -ArgumentList '--test' -WindowStyle Hidden -PassThru -Wait
    if($job.ExitCode -ne 0){throw 'Pipe fixture failed'}
    Write-Output 'PASS pipe fixture'
}
if($Preview){
  foreach($suffix in @('', '-en')){
    $png=Join-Path $bin ('studio-'+[guid]::NewGuid().ToString('N')+'.png')
    $p=Start-Process -FilePath $exe -ArgumentList @(('--render-demo'+$suffix),('"'+$png+'"')) -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode -ne 0){throw 'Studio sample render failed'}
    Copy-Item -LiteralPath $png -Destination "$bin\studio$suffix.png" -Force
    Remove-Item -LiteralPath $png
  }
}
Write-Output "Built $exe"
