<#
.SYNOPSIS
  Tests Complete-GitHubRelease.ps1 against a made-up release; no real release is read or changed.

.DESCRIPTION
  A function named gh stands in for the GitHub command line, so the script under test reads and
  changes a release held in memory. Throws on the first case that does not end as it should.
#>
$ErrorActionPreference = 'Stop'
$dist = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
New-Item -ItemType Directory -Path $dist | Out-Null
Set-Content -LiteralPath (Join-Path $dist 'a.zip') -Value 'first' -NoNewline
Set-Content -LiteralPath (Join-Path $dist 'b.nupkg') -Value 'second!' -NoNewline

# The asset the GitHub release holds once the file has been uploaded whole.
function New-Asset([string]$Path) {
    $file = Get-Item -LiteralPath $Path
    @{ name = $file.Name; size = $file.Length; state = 'uploaded'; digest = "sha256:$((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant())" }
}

function gh {
    $global:LASTEXITCODE = 0
    $verb = $args[1]
    $global:fakecalls.Add("$verb $($args -join ' ')")
    if ($verb -eq 'view') { return $global:fakerelease | ConvertTo-Json -Depth 4 }
    if ($verb -eq 'upload') {
        if ($global:fakeuploadFails) { $global:LASTEXITCODE = 1; return }
        if ($global:fakeuploadIsLost) { return }
        foreach ($path in $args | Where-Object { "$_".StartsWith($dist) }) {
            $asset = New-Asset $path
            $global:fakerelease.assets = @($global:fakerelease.assets | Where-Object name -ne $asset.name) + $asset
        }
    }
    if ($verb -eq 'edit') { $global:fakerelease.isDraft = $false }
}

function Invoke-Case([string]$Name, [string]$Tag, [bool]$Draft, [object[]]$Assets, [string]$Verbs, [string]$Failure, [switch]$UploadFails, [switch]$UploadIsLost) {
    $global:fakerelease = @{ isDraft = $Draft; assets = $Assets }
    $global:fakecalls = [Collections.Generic.List[string]]::new()
    $global:fakeuploadFails = $UploadFails.IsPresent
    $global:fakeuploadIsLost = $UploadIsLost.IsPresent
    $thrown = ''
    try { & (Join-Path $PSScriptRoot 'Complete-GitHubRelease.ps1') -Tag $Tag -Repository 'o/r' -DistDirectory $dist 6> $null | Out-Null }
    catch { $thrown = $_.Exception.Message }
    $ran = ($global:fakecalls | ForEach-Object { $_.Split(' ')[0] }) -join ' '
    if ($ran -ne $Verbs) { throw "${Name}: ran '$ran', not '$Verbs'" }
    if ($Failure ? ($thrown -notlike "*$Failure*") : $thrown) { throw "${Name}: ended with '$thrown', not '$Failure'" }
    Write-Host "ok  $Name"
}

try {
    $a = New-Asset (Join-Path $dist 'a.zip')
    $b = New-Asset (Join-Path $dist 'b.nupkg')
    # What the release holds of b.nupkg after another build made it: the same length, as SHA256SUMS has, or another.
    $otherSameSize = @{ name = 'b.nupkg'; size = 7; state = 'uploaded'; digest = 'sha256:00' }
    $otherSize = @{ name = 'b.nupkg'; size = 3; state = 'uploaded'; digest = 'sha256:00' }
    $halfA = @{ name = 'a.zip'; size = 5; state = 'starter'; digest = $null }
    $halfB = @{ name = 'b.nupkg'; size = 7; state = 'starter'; digest = $null }

    Invoke-Case 'a public, complete release is left alone' 'v1.2.3' $false @($a, $b) 'view'
    Invoke-Case 'a public, complete release of another build is left alone' 'v1.2.3' $false @($a, $otherSize) 'view'
    Invoke-Case 'a missing file is uploaded' 'v1.2.3' $false @($a) 'view upload view'
    Invoke-Case 'a half uploaded file is uploaded again' 'v1.2.3' $false @($a, $halfB) 'view upload view'
    Invoke-Case 'an empty draft is filled and published' 'v1.2.3' $true @() 'view upload edit view'
    if ($global:fakecalls[2] -notlike '*--latest') { throw "a full release is published as latest: $($global:fakecalls[2])" }
    Invoke-Case 'a pre-release draft is never latest' 'v1.2.3-preview.1' $true @($a, $b) 'view edit view'
    if ($global:fakecalls[1] -notlike '*--latest=false') { throw "a pre-release is published as not latest: $($global:fakecalls[1])" }
    Invoke-Case 'another build never completes a release' 'v1.2.3' $false @($otherSize) 'view' -Failure 'another build: b.nupkg'
    Invoke-Case 'another build of the same size never completes a release' 'v1.2.3' $false @($halfA, $otherSameSize) 'view' -Failure 'another build: b.nupkg'
    Invoke-Case 'another build never completes a draft' 'v1.2.3' $true @($otherSameSize) 'view' -Failure "Re-run failed jobs"
    Invoke-Case 'an asset with no digest cannot be shown to be of this build' 'v1.2.3' $false @(@{ name = 'b.nupkg'; size = 7; state = 'uploaded' }) 'view' -Failure 'another build'
    Invoke-Case 'a failed upload fails the step' 'v1.2.3' $false @($a) 'view upload' -Failure 'failed with exit code 1' -UploadFails
    Invoke-Case 'a file still missing fails the step' 'v1.2.3' $false @($a) 'view upload view' -Failure 'still lacks: b.nupkg' -UploadIsLost
}
finally {
    Remove-Item -LiteralPath $dist -Recurse -Force
    Remove-Variable -Scope Global -Name fake*
}
