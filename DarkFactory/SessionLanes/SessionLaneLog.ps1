# Writes the session lanes' trace in <clone>.logs, beside the clone and so outside git, in the lines
# Audit/Tools/Measure-FactoryProcess.ps1 reads: "HH:mm:ss L<lane> <ID or -> <verb> <text>", local time (BL-7579).
# DarkFactory-<stamp>-L<n>.log holds one stretch of lane n's work, from the status that starts it to `stop`, so that the file's
# first and last lines are the lane's minutes. DarkFactory-<stamp>-L0.log holds how tasks ended, as the board showed it.
# Only task numbers, verbs and counts are written: no title, step, prompt or name. A session lane keeps no record of its
# tokens or cost, so each claim says they are unknown. A log that cannot be written is a warning, never a failure.
# Dot-sourced after SessionLanePaths.ps1 and SessionLaneState.ps1.

function Get-SessionLaneLogDir {
    $folder = "$(Get-MainCheckout).logs"
    if (Test-Path -LiteralPath $folder -PathType Leaf) { throw "$folder is a file, not the log folder." }
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { $null = New-Item -ItemType Directory -Force -Path $folder }
    return $folder
}

function Add-SessionLaneLogLine {
    param([string]$File, [datetime]$At, [int]$Lane, [string]$Id, [string]$Verb, [string]$Text = '')
    $time = $At.ToString('HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture)
    [IO.File]::AppendAllText($File, "$time L$Lane $Id $Verb $Text".TrimEnd() + "`r`n")
}

function Get-LastTaskEvents {
    # Each task's latest claim or ending in the trace, keyed by its number.
    param([string]$Folder)
    $last = @{}
    $files = @(Get-ChildItem -LiteralPath $Folder -File -Filter 'DarkFactory-*-L*.log' |
        Where-Object { $_.LastWriteTime -gt (Get-Date).AddDays(-45) } | Sort-Object @{ Expression = { $_.Name -like '*-L0.log' } }, Name)
    foreach ($file in $files) {
        if ($file.Name -notmatch '^DarkFactory-(\d{8})-\d{6}-L\d+\.log$') { continue }
        $day = [datetime]::ParseExact($Matches[1], 'yyyyMMdd', [Globalization.CultureInfo]::InvariantCulture)
        $previous = [timespan]::Zero
        foreach ($line in [IO.File]::ReadAllLines($file.FullName)) {
            if ($line -notmatch '^(\d\d:\d\d:\d\d) L\d+ (\S+) (\S+) ?(.*)$') { continue }
            $time = [timespan]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture)
            $id = $Matches[2]; $verb = $Matches[3]; $text = $Matches[4]
            if ($time -lt $previous) { $day = $day.AddDays(1) }
            $previous = $time
            if ($id -notmatch '^BL-\d+$' -or $verb -cnotin 'claim', 'DONE', 'REQUEUE', 'BLOCKED', 'PARKED') { continue }
            if (-not $last.ContainsKey($id) -or ($day + $time) -ge $last[$id].At) { $last[$id] = [pscustomobject]@{ At = $day + $time; Verb = $verb; Text = $text } }
        }
    }
    return $last
}

function Get-TaskReturnCount {
    # How often the task has been sent back from Doing to Backlog, by its own Log.
    param([string[]]$TaskLines)
    return @($TaskLines -match '^- .*Doing -> Backlog').Count
}

function Test-OpenSessionClaim {
    # Whether a task's latest event is a claim a session lane wrote. A claim without returns= is from RunDarkFactory.ps1.
    param($LastEvent)
    return [bool]($LastEvent -and $LastEvent.Verb -ceq 'claim' -and $LastEvent.Text -match 'returns=')
}

function Test-ReturnedSinceClaim {
    param($Claim, [int]$Returns)
    return $Claim.Text -match 'returns=(\d+)' -and $Returns -gt [int]$Matches[1]
}

function Read-SharedBoardTask {
    # The task's folder and return count on origin/work/dark-factory, or nothing when it is not there.
    param([string]$Id)
    $ErrorActionPreference = 'Continue'   # git reports progress on stderr, which Windows PowerShell takes for an error
    $root = Get-MainCheckout
    git -C $root fetch -q origin work/dark-factory
    $path = @(git -C $root ls-tree -r --name-only origin/work/dark-factory Tasks | Where-Object { $_ -match "/$Id-" })[0]
    if (-not $path) { return }
    return [pscustomobject]@{ State = $path.Split('/')[1]; Returns = Get-TaskReturnCount @(git -C $root show "origin/work/dark-factory:$path") }
}

function Write-SessionLaneStatusLog {
    # One status of a lane as a line of its current stretch. A claim is written when the trace holds no open one for the
    # task, so a lane that takes up a claimed task again, or takes it over, claims nothing.
    param([int]$Lane, [string]$Task, [string]$Phase)
    try {
        $folder = Get-SessionLaneLogDir
        $now = Get-Date
        $file = @(Get-ChildItem -LiteralPath $folder -File -Filter "DarkFactory-*-L$Lane.log" | Sort-Object Name | Select-Object -Last 1)[0]
        # A stretch ends at `stop`, or after 12 silent hours: its session is gone, and the gap is no lane time.
        $tail = if ($file) { "$(@([IO.File]::ReadAllLines($file.FullName))[-1])" }
        if ($file -and ($file.LastWriteTime -lt $now.AddHours(-12) -or $tail -cmatch '^\S+ L\d+ \S+ stop\b')) { $file = $null }
        $id = if ($Task -match '^BL-\d+$') { $Task } else { '-' }
        if ($Phase -eq 'finished') {
            if ($file) { Add-SessionLaneLogLine $file.FullName $now $Lane $id 'stop' }
            return
        }
        $path = if ($file) { $file.FullName } else { Join-Path $folder "DarkFactory-$($now.ToString('yyyyMMdd-HHmmss'))-L$Lane.log" }
        # The lane's own last line names the task: nothing changed, so the board need not be read.
        if ($id -eq '-' -or ($file -and $tail -cmatch "^\S+ L\d+ $id (claim|step)\b")) { Add-SessionLaneLogLine $path $now $Lane $id 'step'; return }
        $last = (Get-LastTaskEvents $folder)[$id]
        $board = Read-SharedBoardTask $id
        $returns = if ($board) { $board.Returns } else { 'unknown' }
        $isClaimed = Test-OpenSessionClaim $last
        if ($isClaimed -and $board -and (Test-ReturnedSinceClaim $last $board.Returns)) {
            Add-SessionLaneLogLine $path $now $Lane $id 'REQUEUE' 'returned to Backlog since its last claim'
            $isClaimed = $false
        }
        if ($isClaimed -or ($board -and $board.State -eq 'Done')) { Add-SessionLaneLogLine $path $now $Lane $id 'step' }
        else { Add-SessionLaneLogLine $path $now $Lane $id 'claim' "returns=$returns tokens=unknown cost=unknown" }
    }
    catch { Write-Warning "The lane log was not written: $($_.Exception.Message)" }
}

function Write-SessionLaneOutcomeLog {
    # Every claimed task that has since left Doing, or was sent back and claimed again, as the board in $Tree shows it.
    # The line's time is when it was seen, which is when the task ended only for a task the caller has just moved.
    param([string]$Tree)
    try {
        Invoke-WithLaneStateLock {
            $folder = Get-SessionLaneLogDir
            $now = Get-Date
            $file = Join-Path $folder "DarkFactory-$($now.ToString('yyyyMMdd-HHmmss'))-L0.log"
            $events = Get-LastTaskEvents $folder
            $open = @($events.Keys | Where-Object { Test-OpenSessionClaim $events[$_] } | Sort-Object)
            if (-not $open) { return }
            $board = (Get-Item -LiteralPath (Join-Path $Tree 'Tasks')).FullName
            $tasks = @{}
            foreach ($item in Get-ChildItem -LiteralPath $board -Recurse -File -Filter 'BL-*.md') {
                if ($item.Name -match '^(BL-\d+)-') { $tasks[$Matches[1]] = $item }
            }
            foreach ($id in $open) {
                $task = $tasks[$id]
                if (-not $task) { continue }
                $state = $task.FullName.Substring($board.Length + 1).Split([char[]]'\/')[0]
                $verb = switch ($state) { 'Done' { 'DONE' } 'Blocked' { 'BLOCKED' } 'Deferred' { 'PARKED' } 'Backlog' { 'REQUEUE' } }
                # Sent back and claimed again with no status in between: that return is logged too.
                $returned = Test-ReturnedSinceClaim $events[$id] (Get-TaskReturnCount @([IO.File]::ReadAllLines($task.FullName)))
                if ($returned -and $verb -cne 'REQUEUE') { Add-SessionLaneLogLine $file $now 0 $id 'REQUEUE' 'seen on the board' }
                if ($verb) { Add-SessionLaneLogLine $file $now 0 $id $verb 'seen on the board' }
            }
        }
    }
    catch { Write-Warning "The lane log was not written: $($_.Exception.Message)" }
}
