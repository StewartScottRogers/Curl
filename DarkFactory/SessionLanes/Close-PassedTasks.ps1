# Moves to Done every task in Doing whose code is in a CI run that passed completely and whose own criteria are all ticked, then
# publishes the board. Usage: pwsh -NoProfile -File Close-PassedTasks.ps1 -Run <CI run id> [-WhatIf]
[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)][string]$Run)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
. (Join-Path $PSScriptRoot 'SessionLaneState.ps1')
. (Join-Path $PSScriptRoot 'SessionLaneLog.ps1')
$branch = 'work/dark-factory'; $root = Get-MainCheckout
$ci = gh run view $Run -R (Get-RepositorySlug) --json headSha,status,conclusion | ConvertFrom-Json
if ($ci.status -cne 'completed' -or $ci.conclusion -cne 'success') { throw "CI run $Run is $($ci.status)/$($ci.conclusion), not completed/success." }
# A worktree of its own for board moves, so no checkout with work in it changes.
$tree = Join-Path $root '.claude/worktrees/tasks'
if (-not (Test-Path -LiteralPath $tree)) { git -C $root worktree add -q --detach $tree "origin/$branch" }
if (@(git -C $tree status --porcelain).Count) { throw "$tree has uncommitted changes." }
git -C $tree fetch -q origin
git -C $tree checkout -q --detach "origin/$branch"
$utf8 = New-Object Text.UTF8Encoding $false; $closed = @(); $since = [DateTime]::UtcNow.AddDays(-30).ToString('yyyy-MM-dd')
# One search of the history for all tasks; one for each took most of this script's time.
$commits = @(git -C $tree log HEAD "--since=$since" '--format=%H %s' -- . ':(exclude)Tasks')
if ($LASTEXITCODE -or -not $commits) { throw 'git log found no commits.' }
foreach ($path in [IO.Directory]::GetFiles((Join-Path $tree 'Tasks/Doing'), 'BL-*.md')) {
    $id = [regex]::Match([IO.Path]::GetFileName($path), '^BL-\d+').Value
    $code = @($commits | Where-Object { $_ -match "$id\b" } | ForEach-Object { $_.Substring(0, 40) })
    if (-not $code) { "$id  in progress"; continue }
    $late = @($code | Where-Object { git -C $tree merge-base --is-ancestor $_ $ci.headSha; $LASTEXITCODE -ne 0 })
    if ($late) { "$id  code not in this run ($($late[0].Substring(0, 10)))"; continue }
    $text = [IO.File]::ReadAllText($path)
    $ticked = $text
    foreach ($criterion in '`dotnet build -warnaserror` is clean', 'Changed libraries stay inside the four quality gates') { $ticked = $ticked.Replace("- [ ] $criterion", "- [x] $criterion") }
    $open = @([regex]::Matches($ticked, '(?m)^- \[ \].*$') | ForEach-Object { $_.Value.Trim() })
    if ($open) { "$id  OPEN: $($open -join ' / ')"; continue }
    if (-not $PSCmdlet.ShouldProcess($id, 'move to Done')) { continue }
    [IO.File]::WriteAllText($path, $ticked, $utf8)
    $null = & (Get-FactoryPowerShellExe) -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tree '.claude/skills/task-board/task-board.ps1') move -Id $id -To Done -Reason "CI run $Run passed"
    if ($LASTEXITCODE) { throw "The board refused to close $id." }
    $closed += $id; "$id  closed"
}
if (-not $closed) {
    if (-not $WhatIfPreference) { Write-SessionLaneOutcomeLog $tree }
    'nothing to close'; return
}
git -C $tree add -A Tasks
git -C $tree commit -q -m "chore(tasks): close $($closed.Count) fixes CI passed" -m ($closed -join ', ') -m '[skip ci]'
Push-WithRebase $tree $branch
"pushed $($closed.Count) closed"
Write-SessionLaneOutcomeLog $tree
& (Join-Path $PSScriptRoot 'Publish-LaneBoard.ps1')
