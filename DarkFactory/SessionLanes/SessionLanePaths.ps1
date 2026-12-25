# Where the session lane scripts work, found from the clone they run in: never a fixed drive, user or folder name.
# Dot-sourced by the scripts beside it.
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'Platform.ps1')
$env:GIT_DIR = $null   # a value inherited from another program breaks every git call; Remove-Item would do nothing under -WhatIf

function Get-MainCheckout {
    # The clone's own folder, also when this script runs from one of its worktrees.
    $first = @(git -C $PSScriptRoot worktree list --porcelain)[0]
    if ($first -notmatch '^worktree (.+)$') { throw 'This script must run from a clone of the repository.' }
    return $Matches[1]
}

function Get-SessionLaneStateDir {
    # Beside the clone, like the lanes. Nothing here is needed to carry on elsewhere: the board branch holds the lanes' state.
    $folder = "$(Get-MainCheckout).lanes/session"
    if (-not (Test-Path -LiteralPath $folder)) { $null = New-Item -ItemType Directory -Force -Path $folder }
    return $folder
}

function Get-RepositorySlug {
    $url = "$(git -C $PSScriptRoot remote get-url origin)".Trim()
    if ($url -notmatch '[:/]([^/:]+/[^/]+?)(\.git)?/?$') { throw "The origin remote is not a GitHub address: $url" }
    return $Matches[1]
}

function Push-WithRebase {
    # Pushes a worktree's HEAD to a branch, rebasing on it and trying again when another lane pushed first.
    param([string]$Worktree, [string]$Branch)
    foreach ($attempt in 1..5) {
        $ErrorActionPreference = 'Continue'   # git reports progress on stderr, which Windows PowerShell takes for an error
        git -C $Worktree push -q origin "HEAD:$Branch"
        if ($LASTEXITCODE -eq 0) { return }
        git -C $Worktree fetch -q origin
        git -C $Worktree rebase -q "origin/$Branch"
        if ($LASTEXITCODE) { git -C $Worktree rebase --abort; throw "Rebasing on origin/$Branch met a conflict; nothing was pushed." }
    }
    throw "Pushing to $Branch was refused 5 times."
}
