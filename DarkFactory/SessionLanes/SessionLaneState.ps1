# Reads and writes what each session lane is doing. A computer that has no copy yet starts from the board branch, so a shift
# can be carried on from any clone. Dot-sourced after SessionLanePaths.ps1.
function Read-SessionLaneState {
    $file = Join-Path (Get-SessionLaneStateDir) 'lanes.json'
    if (Test-Path -LiteralPath $file) { $json = [IO.File]::ReadAllText($file) }
    else {
        $root = Get-MainCheckout
        git -C $root fetch -q origin board
        $json = if ($LASTEXITCODE -eq 0) { @(git -C $root show FETCH_HEAD:status.json) -join "`n" } else { '' }
    }
    $read = if ($json) { $json | ConvertFrom-Json } else { $null }
    if ($null -eq $read -or $read.state -eq 'ended') { return [pscustomobject]@{ shift = "session-$([DateTime]::UtcNow.ToString('yyyyMMdd'))"; lanes = @() } }
    return [pscustomobject]@{ shift = $read.shift; lanes = @($read.lanes) }
}

# Runs one read, change and publish of the lanes' state while no other lane on this computer does the same, so that two lanes
# reporting at once never undo each other's update. A caller that already holds the lock may take it again.
function Invoke-WithLaneStateLock {
    param([scriptblock]$Script)
    $lock = New-Object Threading.Mutex $false, 'Local\CurlLaneBoard'
    $held = $false
    try {
        try { $held = $lock.WaitOne(120000) } catch [Threading.AbandonedMutexException] { $held = $true }
        if (-not $held) { throw 'Another lane has held the board for two minutes.' }
        & $Script
    }
    finally { if ($held) { $lock.ReleaseMutex() }; $lock.Dispose() }
}

function Write-SessionLaneState {
    param($Session)
    $json = [ordered]@{ shift = $Session.shift; lanes = @($Session.lanes) } | ConvertTo-Json -Depth 6
    [IO.File]::WriteAllText((Join-Path (Get-SessionLaneStateDir) 'lanes.json'), $json, (New-Object Text.UTF8Encoding $false))
}
