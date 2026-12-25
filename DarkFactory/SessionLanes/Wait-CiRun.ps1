# Waits until a CI run on a branch passes or has a failed job, prints it and ends. Runs finished before it started are left out,
# and so are cancelled ones. Usage: pwsh -NoProfile -File Wait-CiRun.ps1 [-Branch <name>] [-Commit <sha>] [-Hours 4]
# With -Commit only runs on that commit count, those already finished too.
param([string]$Branch = 'work/dark-factory', [string]$Commit = '', [double]$Hours = 4)
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
$slug = Get-RepositorySlug
function Get-CiRuns {
    $json = gh run list -R $slug --workflow CI --branch $Branch --limit 40 --json databaseId,headSha,status,conclusion
    if ($LASTEXITCODE) { return $null }
    return @(($json | ConvertFrom-Json) | ForEach-Object { $_ })
}
$finished = @{}
if (-not $Commit) { foreach ($run in Get-CiRuns) { if ($run.status -eq 'completed') { $finished["$($run.databaseId)"] = $true } } }
$end = [DateTime]::UtcNow.AddHours($Hours)
while ([DateTime]::UtcNow -lt $end) {
    foreach ($run in Get-CiRuns) {
        if ($null -eq $run -or $finished["$($run.databaseId)"] -or $run.conclusion -eq 'cancelled') { continue }
        if ($Commit -and -not $run.headSha.StartsWith($Commit)) { continue }
        if ($run.status -notin 'completed', 'in_progress') { continue }
        $view = gh run view $run.databaseId -R $slug --json status,conclusion,jobs | ConvertFrom-Json
        if (-not $view) { continue }
        $failed = @($view.jobs | Where-Object { $_.conclusion -in 'failure', 'timed_out' })
        if ($failed -or ($view.status -eq 'completed' -and $view.conclusion -ne 'cancelled')) {
            "RUN $($run.databaseId) $($run.headSha.Substring(0, 10)) $($view.status)/$($view.conclusion)"
            $failed | ForEach-Object { "  $($_.name): $($_.conclusion)" }
            exit 0
        }
    }
    Start-Sleep -Seconds 75
}
"No CI run finished in $Hours hours."
exit 1
