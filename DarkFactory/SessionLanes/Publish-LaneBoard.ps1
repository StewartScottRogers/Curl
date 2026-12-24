# Publishes the lanes' state as status.json on the board branch, the only branch it may force-push (CLAUDE.md, "Git and GitHub").
# Usage: pwsh -NoProfile -File Publish-LaneBoard.ps1 [-State running|ended] [-EveryMinutes 4]
# With -EveryMinutes it publishes again and again until no lane is active. The coordinator runs that in the background, so the page
# stays fresh while its lanes work, and goes stale by itself when the coordinator's session is gone.
param([ValidateSet('running', 'ended')][string]$State = 'running', [ValidateRange(0, 9)][int]$EveryMinutes = 0)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
. (Join-Path $PSScriptRoot 'SessionLaneState.ps1')
if ($EveryMinutes) {
    while (@((Read-SessionLaneState).lanes | Where-Object { $_.phase -ne 'finished' }).Count) {
        try { & $PSCommandPath } catch { "not published, trying again in $EveryMinutes minutes: $_" }
        Start-Sleep -Seconds (60 * $EveryMinutes)
    }
    'no lane is active'
    return
}
Invoke-WithLaneStateLock {
$now = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
$session = Read-SessionLaneState
foreach ($lane in $session.lanes) { if ($lane.phase -ne 'finished') { $lane.heartbeatAt = $now } }
Write-SessionLaneState $session
$json = [ordered]@{ schema = 1; shift = $session.shift; branch = 'work/dark-factory'; state = $State; publishedAt = $now; autoLanes = $null; lanes = @($session.lanes) } | ConvertTo-Json -Depth 6
$root = Get-MainCheckout
$file = Join-Path (Get-SessionLaneStateDir) "status-$PID.json"
$index = Join-Path (Get-SessionLaneStateDir) "status-$PID.index"   # a throwaway index, so the checkout's own never changes
try {
    [IO.File]::WriteAllText($file, $json, (New-Object Text.UTF8Encoding $false))
    $blob = "$(git -C $root hash-object -w -- $file)".Trim()
    $env:GIT_INDEX_FILE = $index
    git -C $root update-index --add --cacheinfo "100644,$blob,status.json"
    $tree = "$(git -C $root write-tree)".Trim()
}
finally { Remove-Item Env:GIT_INDEX_FILE, $file, $index -ErrorAction SilentlyContinue }
if (@(git -C $root ls-tree --name-only $tree) -join '' -ne 'status.json') { throw 'The board commit would hold something other than status.json.' }
$commit = "$(git -C $root commit-tree $tree -m "chore(board): lane status $now")".Trim()
if ($commit -notmatch '^[0-9a-f]{40}$') { throw 'No board commit was made.' }
$ErrorActionPreference = 'Continue'
git -C $root push -q --force origin "${commit}:refs/heads/board"
if ($LASTEXITCODE) { throw 'Pushing the board branch failed.' }
"published $State, $(@($session.lanes | Where-Object { $_.phase -ne 'finished' }).Count) lanes active, commit $($commit.Substring(0, 10))"
}
