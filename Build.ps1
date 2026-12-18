$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$meta=Import-PowerShellDataFile ./Version.psd1
if($meta.Version -notmatch '^\d+\.\d+\.\d+$'){throw 'Use a numeric x.y.z version.'}
$code=([guid]$meta.ProductCode).ToString("B").ToUpper()
New-Item -ItemType Directory -Force out,work | Out-Null
'static class BuildInfo {public const string Version="'+$meta.Version+'";public const string ProductCode="'+$code+'";}' | Set-Content work\Version.cs -Encoding ascii
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/reference:System.Net.Http.dll','/reference:System.Web.Extensions.dll','src\ChampionsArchive.cs','src\Updates.cs','src\Dashboard.cs','src\Storage.cs','work\Version.cs')
& $csc /target:winexe /win32icon:src\Archive.ico /out:out\ChampionsArchive.exe @common
if($LASTEXITCODE){throw 'App build failed'}
& $csc /main:T28 /out:work\Tests.exe @common tests\Dialogue.cs tests\Updates.cs tests\Dashboard.cs
if($LASTEXITCODE){throw 'Test build failed'}
& .\work\Tests.exe
if($LASTEXITCODE){throw 'Tests failed'}
& pwsh -NoProfile -File build\Package.ps1
if($LASTEXITCODE){throw 'Package failed'}
$msi=Get-Content work\packagepath.txt
& $csc /nologo /target:winexe /win32icon:src\Archive.ico "/resource:$msi,package" /resource:src\HeroChat.png,logo /out:out\ChampionsChatArchive-Setup.exe build\Setup.cs work\Version.cs
if($LASTEXITCODE){throw 'Setup build failed'}
Compress-Archive -Path out\ChampionsArchive.exe,QuickStart.txt -DestinationPath out\ChampionsArchive-Portable.zip -Force
Get-FileHash out\ChampionsChatArchive-Setup.exe,out\ChampionsArchive-Portable.zip | ForEach-Object {$_.Hash+'  '+(Split-Path $_.Path -Leaf)} | Set-Content out\SHA256SUMS.txt -Encoding ascii
