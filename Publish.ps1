$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!(Get-Command gh -ErrorAction SilentlyContinue)){throw 'Install GitHub CLI and sign in first.'}
if(git status --porcelain){throw 'Commit changes before releasing.'}
$commit=git rev-parse HEAD
$remote=git ls-remote https://github.com/thecoffeemagegaming/ChampionsChatArchive.git refs/heads/main
if(!$commit -or !$remote -or ($remote -split '\s+')[0] -ne $commit){throw 'Push your commit to main before publishing.'}
$tag='v'+(Import-PowerShellDataFile ./Version.psd1).Version
& ./Build.ps1
gh release create $tag out/ChampionsChatArchive-Setup.exe out/ChampionsArchive-Portable.zip out/SHA256SUMS.txt --repo thecoffeemagegaming/ChampionsChatArchive --target $commit --title "Champions Chat Archive $tag" --generate-notes
if($LASTEXITCODE){throw 'GitHub release failed'}
