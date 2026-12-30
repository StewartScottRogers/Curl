<#
.SYNOPSIS
  Makes a tag's GitHub release public with every built file, or fails.

.DESCRIPTION
  Run by release.yml's release job after the release of -Tag was created or found, and before
  anything is pushed to nuget.org, which cannot be undone. A job that ended part way through
  "gh release create" can leave a draft, or a release that lacks files, behind; a repeat of the
  job finds it. This uploads every file of -DistDirectory that the release lacks or holds half
  uploaded, publishes a draft (latest for a tag without a hyphen, never latest for one with),
  then reads the release again and throws unless it is public and holds every file.

  A release that is already public and holds every file is left as it is, whatever the bytes of
  -DistDirectory: "Re-run all jobs" builds the files again, and they differ from the released ones.
  For the same reason nothing is uploaded, and the script throws, when a file the release holds
  is not byte for byte the one in -DistDirectory: SHA256SUMS would not fit a mix of two builds.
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

# The asset of $release that holds all of a file named $name, or nothing.
function Get-WholeAsset($release, [string]$name) {
    $release.assets | Where-Object { $_.name -ceq $name -and $_.state -eq 'uploaded' }
}

# The files of $files that $release does not hold.
function Get-LackingFile($release, $files) {
    foreach ($file in $files) {
        if (-not (Get-WholeAsset $release $file.Name)) { $file }
    }
}

# The files of $files that $release holds with other bytes, or with no SHA-256 to compare.
function Get-OtherBuildFile($release, $files) {
    foreach ($file in $files) {
        $asset = Get-WholeAsset $release $file.Name
        if ($asset -and $asset.digest -ne "sha256:$((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant())") { $file }
    }
}

# Throws when uploading to $release, or having uploaded to it, would leave it with files of two builds.
function Assert-OneBuild($release, $files) {
    $other = @(Get-OtherBuildFile $release $files)
    if ($other.Count -gt 0) {
        throw ("The release $Tag is unfinished and holds files of another build: $($other.Name -join ', '). Nothing more is put beside them. " +
            "Run 'Re-run failed jobs' on the run that made the release, which keeps its files; or, with the repository owner's approval, " +
            "delete the release (not the tag) and run this job again.")
    }
}

$files = @(Get-ChildItem -LiteralPath $DistDirectory -File)
if ($files.Count -eq 0) { throw "$DistDirectory holds no files to release" }

$release = Read-Release
$lacking = @(Get-LackingFile $release $files)
if (-not $release.isDraft -and $lacking.Count -eq 0) {
    Write-Host "The release $Tag is public and holds all $($files.Count) files; left as it is"
    return
}
if ($lacking.Count -gt 0) {
    Assert-OneBuild $release $files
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
Assert-OneBuild $release $files
Write-Host "The release $Tag is public and holds all $($files.Count) files"
