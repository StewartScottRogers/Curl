# Session lanes

A shift can be run by one interactive Claude Code session, the coordinator, with its lanes as subagents, instead of by
`RunDarkFactory.ps1`. These scripts are its tools. They work from any clone, on any computer: every path is worked out from the
clone, and what they keep beside it (`<clone>.lanes/session`) can be deleted at any time.

## Start on a new computer
1. Install git and PowerShell 7 (`pwsh`), then clone the repository.
2. Run `pwsh -NoProfile -File DarkFactory/SessionLanes/Initialize-Workstation.ps1`: it names what else is missing and where to get
   it, and with `-Lanes <n>` makes the lane worktrees. No secret is kept in the repository; `gh auth login` signs in to GitHub.
3. Read [Handover.md](Handover.md), where the last shift stopped. Look at `Tasks/Doing` on `work/dark-factory` and at the branches `lane-work/lane-<n>`: work another computer left unfinished is there.
   The head of `Save-LaneWork.ps1` says how to take it up.

## Give a computer up
1. `Save-LaneWork.ps1 -Lane <n>` for every lane, and push every other branch worth keeping.
2. `Test-ReadyToRetire.ps1` lists what still exists on that computer only. Go through it until it says READY.

## The coordinator
- Gives each lane a prompt naming its worktree, `LaneBrief.md`, its tasks in order and the ADR numbers it may use. At most seven lanes.
- `Set-LaneStatus.ps1 -Lane <n> -Task BL-<n>` when a lane starts a task, `-Phase finished` when it stops. It publishes the board page.
- `Wait-CiRun.ps1` waits for the next CI result; `Close-PassedTasks.ps1 -Run <id>` closes what a green run covers.
- `Save-LaneWork.ps1 -Lane <n>` for every lane before the session ends, then rewrite `Handover.md`.

## Scripts
| Script | What it does |
|---|---|
| `Invoke-HeavyCommand.ps1` | Runs a build or test when one of the computer's slots is free. `CURL_HEAVY_SLOTS` sets how many. |
| `Set-LaneStatus.ps1` | Records what a lane is doing and publishes the board. |
| `Publish-LaneBoard.ps1` | Publishes the lanes' state to the `board` branch. |
| `Wait-CiRun.ps1` | Waits until a CI run passes or has a failed job. |
| `Test-LaneOnGitHub.ps1` | Has GitHub's computers run the full CI workflow on a lane's committed work before it is pushed. |
| `Close-PassedTasks.ps1` | Moves tasks to `Done` when a fully green run contains their code and their criteria are ticked. |
| `Save-LaneWork.ps1` | Copies a lane's unfinished work to GitHub. |
| `Initialize-Workstation.ps1` | Checks a new computer and makes the lane worktrees. |
| `Test-ReadyToRetire.ps1` | Lists what would be lost if this computer were given up. |
| `Get-ReferenceCurl.ps1` | Downloads and checks the official curl 8.24.0 for Windows. |
| `SessionLanePaths.ps1`, `SessionLaneState.ps1` | Shared by the others. |
