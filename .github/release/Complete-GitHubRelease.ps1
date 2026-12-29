<#
.SYNOPSIS
  Makes a tag's GitHub release public with every built file, or fails.

.DESCRIPTION
  Run by release.yml's release job after the release of -Tag was created or found, and before
  anything is pushed to nuget.org, which cannot be undone. A job that ended part way through
  "gh release create" can leave a draft, or a release that lacks files, behind; a repeat of the
  job finds it. This uploads every file of -DistDirectory that the release lacks, holds at
  another size or holds half uploaded, publishes a draft (latest for a tag without a hyphen,
  never latest for one with), then reads the release again and throws unless it is public and
  holds every file at its size.

  A release that is already public and complete is left as it is.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$DistDirectory
)
$ErrorActionPreference = 'Stop'

function Invoke-Gh([string[]]$Arguments) {
    $output = gh @Arguments
    if ($LASTEXITCODE -ne 0) { throw "gh $($Arguments -join ' ') failed with exit code $LASTEXITCODE" }
    $output
}

function Read-Release {
    Invoke-Gh 'release', 'view', $Tag, '--repo', $Repository, '--json', 'isDraft,assets' | Out-String | ConvertFrom-Json
}

# The files of $files that $release does not hold whole.
function Get-LackingFile($release, $files) {
    foreach ($file in $files) {
        $whole = $release.assets | Where-Object { $_.name -ceq $file.Name -and $_.size -eq $file.Length -and $_.state -eq 'uploaded' }
        if (-not $whole) { $file }
    }
}

$files = @(Get-ChildItem -LiteralPath $DistDirectory -File)
if ($files.Count -eq 0) { throw "$DistDirectory holds no files to release" }

$release = Read-Release
$lacking = @(Get-LackingFile $release $files)
if ($lacking.Count -gt 0) {
    Write-Host "Uploading $($lacking.Count) files the release $Tag lacks: $($lacking.Name -join ', ')"
    Invoke-Gh (@('release', 'upload', $Tag) + @($lacking.FullName) + @('--repo', $Repository, '--clobber'))
}
if ($release.isDraft) {
    Write-Host "Publishing the draft release $Tag"
    $latest = if ($Tag.Contains('-')) { '--latest=false' } else { '--latest' }
    Invoke-Gh 'release', 'edit', $Tag, '--repo', $Repository, '--draft=false', $latest
}

$release = Read-Release
if ($release.isDraft) { throw "The release $Tag is still a draft" }
$lacking = @(Get-LackingFile $release $files)
if ($lacking.Count -gt 0) { throw "The release $Tag still lacks: $($lacking.Name -join ', ')" }
Write-Host "The release $Tag is public and holds all $($files.Count) files"
