# Has GitHub's computers run the full CI workflow on a lane's committed work before it is pushed to work/dark-factory: every fast test on
# Windows and Linux and all four quality gates, the same jobs that a push to work/dark-factory runs. Use it when this computer's
# build slots are taken. The files tested are exactly those of the worktree's HEAD, on the branch lane-check/lane-<n>; each check is
# added on top of the last, so nothing is ever force-pushed. The repository is public, and so is what this sends.
# Usage: pwsh -NoProfile -File Test-LaneOnGitHub.ps1 -Lane <n>
# At most two lanes are checked at a time; the others wait here. It prints the run's result and ends with exit code 0 only when the whole run passed.
param([Parameter(Mandatory)][ValidateRange(1, 99)][int]$Lane)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
$tree = "$(Get-MainCheckout).lanes/lane-$Lane"
if (-not (Test-Path -LiteralPath $tree)) { throw "$tree does not exist." }
$open = @(git -C $tree status --porcelain -- . ':(exclude)handoff')   # handoff/ holds a lane's own notes, which are never committed
if ($open) { throw "$tree has uncommitted changes, which would not be tested. Commit them first: $($open -join ', ')" }
$branch = "lane-check/lane-$Lane"
$ErrorActionPreference = 'Continue'   # git reports progress on stderr, which Windows PowerShell takes for an error
# Asked before the wait: a push by another lane during the wait must not cost this one its turn.
git -C $tree fetch -q origin work/dark-factory
if ($LASTEXITCODE) { throw 'Fetching work/dark-factory failed.' }
$base = "$(git -C $tree rev-parse FETCH_HEAD)".Trim()
git -C $tree merge-base --is-ancestor $base HEAD
if ($LASTEXITCODE) { throw 'The lane is behind work/dark-factory. Rebase first, so that what is tested is what will be pushed.' }
# Lane checks share GitHub's computers with the runs on work/dark-factory that close tasks. More than two at once kept
# finished tasks waiting for hours on 2026-12-27, so this waits for its turn.
$slug = Get-RepositorySlug
$end = [DateTime]::UtcNow.AddHours(3)
while ($true) {
    $json = gh run list -R $slug --workflow CI --limit 60 --json headBranch,status
<<<<<<< HEAD
    $others = $null   # stays $null when GitHub did not answer; an "if" used as a value would turn an empty list into $null too
=======
    # Not an if-expression: that turns "no other check" from an empty array into $null, which reads as "could not ask".
    $others = $null
>>>>>>> f845b63e4c (fix(lanes): let a lane check start when no other is running, instead of waiting three hours)
    if (-not $LASTEXITCODE) { $others = @(($json | ConvertFrom-Json) | Where-Object { $_.status -ne 'completed' -and $_.headBranch -like 'lane-check/*' -and $_.headBranch -ne $branch }) }
    if ($null -ne $others -and $others.Count -lt 2) { break }
    if ([DateTime]::UtcNow -gt $end) { throw 'Two other lane checks were still running after 3 hours.' }
    Start-Sleep -Seconds 60
}
$parents = @('-p', 'HEAD')
if (@(git -C $tree ls-remote origin "refs/heads/$branch")) {
    git -C $tree fetch -q origin $branch
    if ($LASTEXITCODE) { throw 'Fetching the last check failed.' }
    $parents += '-p', "$(git -C $tree rev-parse FETCH_HEAD)".Trim()
}
$commit = "$(git -C $tree commit-tree 'HEAD^{tree}' @parents -m "test(lane-$Lane): check $("$(git -C $tree rev-parse --short HEAD)".Trim()) before it is pushed, not for merging")".Trim()
if ($commit -notmatch '^[0-9a-f]{40}$') { throw 'No commit was made.' }
git -C $tree push -q origin "${commit}:refs/heads/$branch"
if ($LASTEXITCODE) { throw 'Pushing the check failed.' }
"checking lane ${Lane}: HEAD $("$(git -C $tree rev-parse --short HEAD)".Trim()) as $($commit.Substring(0, 10)) on $branch"
$result = @(& (Get-FactoryPowerShellExe) -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Wait-CiRun.ps1') -Branch $branch -Commit $commit -Hours 2)
$result
if ($result -match '^RUN \d+ [0-9a-f]+ completed/success$') { "PASSED: the whole CI run passed for lane $Lane's HEAD."; exit 0 }
# A new check cancels this one, so wait for the jobs still running: all faults can then be fixed at once.
$run = [regex]::Match("$result", 'RUN (\d+)').Groups[1].Value
if ($run) {
    'NOT PASSED so far; waiting for the jobs that still run.'
    $end = [DateTime]::UtcNow.AddHours(2)
    while ([DateTime]::UtcNow -lt $end) {
        $view = gh run view $run -R (Get-RepositorySlug) --json status,jobs | ConvertFrom-Json
        if ($view -and $view.status -eq 'completed') {
            $view.jobs | Where-Object { $_.conclusion -in 'failure', 'timed_out' } | ForEach-Object { "  $($_.name): $($_.conclusion), job $($_.databaseId)" }
            break
        }
        Start-Sleep -Seconds 60
    }
}
'NOT PASSED: read the jobs above with gh api repos/<owner>/<repository>/actions/jobs/<job>/logs.'
exit 1
