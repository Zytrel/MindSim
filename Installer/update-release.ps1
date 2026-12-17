# Updates the GitHub releases of MindSim from this folder (needs gh, logged in).
#   .\update-release.ps1                 English release notes for every release in release-notes\
#   .\update-release.ps1 -Tag v1.0.0-Alpha4 -Installer   also moves that tag to origin/main and replaces its installer
param([string]$Tag, [switch]$Installer)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$repo = 'Zytrel/MindSim'
foreach ($notes in Get-ChildItem release-notes\*.md) {
    gh release edit $notes.BaseName -R $repo --notes-file $notes.FullName
    Write-Host "Notes updated: $($notes.BaseName)"
}
if ($Tag -and $Installer) {
    git fetch origin
    git tag -f $Tag origin/main
    git push -f origin $Tag
    $file = "MindGame3D-Setup-$Tag-Release.exe"
    gh release upload $Tag $file -R $repo --clobber
    Write-Host "$Tag now points to origin/main, installer replaced: $file"
}
