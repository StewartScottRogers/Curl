# Copies a lane's unfinished work to GitHub, so that it survives this computer: everything in its worktree git does not ignore,
# except test results and files named after this computer, as one commit on lane-work/lane-<n>. The worktree, its index and its branch stay as they are. Each copy is added on top of
# the last, so nothing is ever force-pushed. The repository is public: a new file whose name suggests a secret stops the copy.
# Usage: pwsh -NoProfile -File Save-LaneWork.ps1 -Lane <n>
# To carry on elsewhere, in the new lane worktree:
#   git fetch origin lane-work/lane-<n>; git checkout --detach FETCH_HEAD^1; git restore --source=FETCH_HEAD --worktree -- .
param([Parameter(Mandatory)][ValidateRange(1, 99)][int]$Lane)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
$tree = "$(Get-MainCheckout).lanes/lane-$Lane"
if (-not (Test-Path -LiteralPath $tree)) { throw "$tree does not exist." }
$changed = @(git -C $tree status --porcelain).Count
$unpushed = @(git -C $tree log --oneline 'origin/work/dark-factory..HEAD').Count
if (-not $changed -and -not $unpushed) { "lane $Lane has no unfinished work"; return }
$suspect = @(git -C $tree ls-files --others --exclude-standard | Where-Object { [IO.Path]::GetFileName($_) -match '(?i)\.(pem|key|pfx|p12|env)$|^\.env|cookie[^/]*\.(txt|jar)$|^(jar|cookies?)$|password|secret|token[^/]*\.(txt|json)$|^\.?_?netrc$' })
if ($suspect) { throw "Not copied: these new files may hold secrets. Delete them, ignore them or commit them on purpose: $($suspect -join ', ')" }

$branch = "lane-work/lane-$Lane"
$index = Join-Path (Get-SessionLaneStateDir) "work-$Lane-$PID.index"
$ErrorActionPreference = 'Continue'   # git warns on stderr, which Windows PowerShell takes for an error
try {
    Copy-Item -LiteralPath "$(git -C $tree rev-parse --path-format=absolute --git-path index)" -Destination $index
    $env:GIT_INDEX_FILE = $index
    # Test results stay here: they are large, can be made again, and carry the user's and the computer's name.
    $local = @('*.cobertura.xml', '*.coverage', '*.trx', "*$([Environment]::MachineName)*") | ForEach-Object { ":(exclude,icase)$_" }
    git -C $tree -c core.safecrlf=false add -A -- . @local
    if ($LASTEXITCODE) { throw 'Reading the worktree failed.' }
    $saved = "$(git -C $tree write-tree)".Trim()
}
finally { Remove-Item Env:GIT_INDEX_FILE, $index -ErrorAction SilentlyContinue }

$parents = @('-p', 'HEAD')
if (@(git -C $tree ls-remote origin "refs/heads/$branch")) {
    git -C $tree fetch -q origin $branch
    if ($LASTEXITCODE) { throw 'Fetching the last copy failed.' }
    $last = "$(git -C $tree rev-parse FETCH_HEAD)".Trim()
    if ("$(git -C $tree rev-parse "$last^{tree}")" -eq $saved) { "lane $Lane is already saved, commit $($last.Substring(0, 10))"; return }
    $parents += '-p', $last
}
$commit = "$(git -C $tree commit-tree $saved @parents -m "wip(lane-$Lane): unfinished work, not for merging" -m '[skip ci]')".Trim()
if ($commit -notmatch '^[0-9a-f]{40}$') { throw 'No commit was made.' }
git -C $tree push -q origin "${commit}:refs/heads/$branch"
if ($LASTEXITCODE) { throw 'Pushing the copy failed.' }
"saved lane ${Lane}: $changed changed files, $unpushed unpushed commits, commit $($commit.Substring(0, 10))"
