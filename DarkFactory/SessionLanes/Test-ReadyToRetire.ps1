# Lists what of this repository exists on this computer only. Run it before giving the computer up; it changes nothing.
# Exits 0 when nothing would be lost and 1 otherwise. Usage: pwsh -NoProfile -File Test-ReadyToRetire.ps1
$ErrorActionPreference = 'Continue'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
$root = Get-MainCheckout
git -C $root fetch -q --all
if ($LASTEXITCODE) { throw 'GitHub could not be reached, so nothing can be compared with it.' }
$found = 0

"Worktrees with changes that are not on GitHub:"
$trees = @(git -C $root worktree list --porcelain | Where-Object { $_ -match '^worktree ' } | ForEach-Object { $_.Substring(9) })
foreach ($tree in $trees) {
    if (-not (Test-Path -LiteralPath $tree)) { continue }
    $changed = @(git -C $tree status --porcelain).Count
    $ahead = @(git -C $tree rev-list HEAD --not --remotes).Count
    if (-not $changed -and -not $ahead) { continue }
    if ($tree -match '\.lanes/lane-(\d+)$') {
        # Saved by Save-LaneWork.ps1 when its branch holds the same files.
        git -C $tree rev-parse -q --verify "refs/remotes/origin/lane-work/lane-$($Matches[1])" > $null
        if ($LASTEXITCODE -eq 0) {
            git -C $tree -c core.safecrlf=false diff --quiet "origin/lane-work/lane-$($Matches[1])" --
            if ($LASTEXITCODE -eq 0 -and -not @(git -C $tree ls-files --others --exclude-standard | Where-Object { -not (git -C $tree ls-tree --name-only "origin/lane-work/lane-$($Matches[1])" -- $_) })) { continue }
        }
    }
    $found++; "  ${tree}: $changed changed files, $ahead commits"
}

"Branches with commits that are not on GitHub:"
foreach ($branch in git -C $root for-each-ref refs/heads '--format=%(refname:short)') {
    $ahead = @(git -C $root rev-list "refs/heads/$branch" --not --remotes).Count
    if ($ahead) { $found++; "  ${branch}: $ahead commits" }
}

$stashes = @(git -C $root stash list).Count
"Stashes: $stashes"
if ($stashes) { $found++ }

"Claude's notes about this project, outside the repository (its rules belong in Documentation/Standing-Rules.md):"
$key = (Resolve-Path -LiteralPath $root).Path -replace '[^A-Za-z0-9]', '-'
$notes = Join-Path $HOME ".claude/projects/$key/memory"
if (Test-Path -LiteralPath $notes) { $count = @(Get-ChildItem -LiteralPath $notes -Filter *.md).Count; if ($count) { $found++ }; "  $count files in $notes" } else { '  none' }

if ($found) { "NOT READY: look at the $found items above first."; exit 1 }
'READY: nothing of this repository exists on this computer only.'
