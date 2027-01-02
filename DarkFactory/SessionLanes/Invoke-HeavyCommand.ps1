# Runs one heavy command (build, test, format, quality gates) at below-normal priority once one of this computer's slots is free,
# so that parallel lanes do not overload it. Every lane on the computer shares the slots.
# Usage: pwsh -NoProfile -File Invoke-HeavyCommand.ps1 -Dir <worktree> -Command "<PowerShell command line>"
# CURL_HEAVY_SLOTS sets the number of slots; without it there is one for every 8 processors, from 1 to 3.
param([Parameter(Mandatory)][string]$Dir, [Parameter(Mandatory)][string]$Command)
$count = [int]$env:CURL_HEAVY_SLOTS
if ($count -lt 1) { $count = [Math]::Max(1, [Math]::Min(3, [Math]::Floor([Environment]::ProcessorCount / 8))) }
$slots = [Threading.WaitHandle[]]@(1..$count | ForEach-Object { New-Object Threading.Mutex $false, "Local\CurlLaneHeavy$_" })
$waited = [Diagnostics.Stopwatch]::StartNew()
$slot = -1
if ($PSVersionTable.PSVersion.Major -lt 6 -or $IsWindows) {
    # Windows serves waiters in turn. Polling beside them would hardly ever find a slot free.
    try { $slot = [Threading.WaitHandle]::WaitAny($slots) }
    catch {
        $abandoned = $_.Exception.GetBaseException()
        if ($abandoned -isnot [Threading.AbandonedMutexException]) { throw }
        $slot = $abandoned.MutexIndex   # its last holder was killed; the slot is ours
    }
}
# Elsewhere .NET cannot wait for any of several named mutexes, so they are polled one by one.
while ($slot -lt 0) {
    foreach ($i in 0..($count - 1)) {
        try { $free = $slots[$i].WaitOne(0) } catch [Threading.AbandonedMutexException] { $free = $true }
        if ($free) { $slot = $i; break }
    }
    if ($slot -lt 0) { Start-Sleep -Milliseconds 500 }
}
$code = 1
try {
    [Console]::Error.WriteLine("heavy: slot $($slot + 1) of $count after waiting $([int]$waited.Elapsed.TotalSeconds) s")
    [Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'   # child processes inherit it
    $env:GIT_DIR = $null
    $env:MSBUILDDISABLENODEREUSE = '1'; $env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'; $env:UseSharedCompilation = 'false'   # no server keeps memory afterwards
    Set-Location -LiteralPath $Dir
    $global:LASTEXITCODE = 0
    & ([scriptblock]::Create($Command))
    $succeeded = $?; $code = $LASTEXITCODE
    if (-not $succeeded -and -not $code) { $code = 1 }
}
finally { $slots[$slot].ReleaseMutex() }
exit $code
