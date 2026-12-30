# Records what one lane is doing and publishes the board. A lane it does not know yet is added.
# Usage: pwsh -NoProfile -File Set-LaneStatus.ps1 -Lane 2 -Task BL-6992 [-Title ..] [-Model ..] [-Why ..] [-Phase working|finished] [-Step ..]
param([Parameter(Mandatory)][int]$Lane, [string]$Task, [string]$Title, [string]$Model, [string]$Why, [ValidateSet('working', 'finished')][string]$Phase = 'working', [string]$Step = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
. (Join-Path $PSScriptRoot 'SessionLaneState.ps1')
. (Join-Path $PSScriptRoot 'SessionLaneLog.ps1')
Invoke-WithLaneStateLock {
$session = Read-SessionLaneState
$now = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
$entry = $session.lanes | Where-Object { $_.lane -eq $Lane }
if (-not $entry) {
    $entry = [pscustomobject]@{ lane = $Lane; task = ''; title = ''; model = ''; modelWhy = ''; phase = ''; step = ''; taskStartedAt = $now; heartbeatAt = $now }
    $session.lanes = @($session.lanes) + $entry | Sort-Object lane
}
if ($Task -and $Task -ne $entry.task) {
    if (-not $Title) {
        # The title as it stands on the shared branch, so no checkout has to be up to date.
        $root = Get-MainCheckout
        git -C $root fetch -q origin work/dark-factory
        $path = @(git -C $root ls-tree -r --name-only FETCH_HEAD Tasks | Where-Object { $_ -match "/$Task-" })[0]
        if (-not $path) { throw "$Task is not on the board; give -Title." }
        $Title = (@(git -C $root show "FETCH_HEAD:$path") -match '^title: ')[0].Substring(7)
    }
    $entry.task = $Task; $entry.title = $Title; $entry.taskStartedAt = $now
}
if ($Model) { $entry.model = $Model }
if ($Why) { $entry.modelWhy = $Why }
$entry.phase = $Phase; $entry.step = $Step
Write-SessionLaneState $session
Write-SessionLaneStatusLog $Lane $entry.task $Phase
& (Join-Path $PSScriptRoot 'Publish-LaneBoard.ps1')
}
