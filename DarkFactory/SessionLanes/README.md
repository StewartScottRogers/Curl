# Session lanes

A shift can be run by one interactive Claude Code session, the coordinator, with its lanes as subagents, instead of by
`RunDarkFactory.ps1`. These scripts are its tools. They work from any clone, on any computer: every path is worked out from the
clone, and what they keep beside it (`<clone>.lanes/session`) can be deleted at any time.

## Start on a new computer
1. Install git, the .NET SDK `global.json` names, PowerShell 7 (`pwsh`) and the GitHub CLI, then sign in with `gh auth login`.
   No secret is kept in the repository.
2. Clone the repository and read `CLAUDE.md`, then this page.
3. Look at `Tasks/Doing` on `work/dark-factory` and at the branches `lane-work/lane-<n>`: work another computer left unfinished is there.
   The head of `Save-LaneWork.ps1` says how to take it up.
4. Add one worktree for each lane: `git worktree add --detach <clone>.lanes/lane-<n> origin/work/dark-factory`.

## The coordinator
- Gives each lane a prompt naming its worktree, `LaneBrief.md`, its tasks in order and the ADR numbers it may use. At most seven lanes.
- `Set-LaneStatus.ps1 -Lane <n> -Task BL-<n>` when a lane starts a task, `-Phase finished` when it stops. It publishes the board page.
- `Wait-CiRun.ps1` waits for the next CI result; `Close-PassedTasks.ps1 -Run <id>` closes what a green run covers.
- `Save-LaneWork.ps1 -Lane <n>` for every lane before the session ends.

## Scripts
| Script | What it does |
|---|---|
| `Invoke-HeavyCommand.ps1` | Runs a build or test when one of the computer's slots is free. `CURL_HEAVY_SLOTS` sets how many. |
| `Set-LaneStatus.ps1` | Records what a lane is doing and publishes the board. |
| `Publish-LaneBoard.ps1` | Publishes the lanes' state to the `board` branch. |
| `Wait-CiRun.ps1` | Waits until a CI run passes or has a failed job. |
| `Close-PassedTasks.ps1` | Moves tasks to `Done` when a fully green run contains their code and their criteria are ticked. |
| `Save-LaneWork.ps1` | Copies a lane's unfinished work to GitHub. |
| `Get-ReferenceCurl.ps1` | Downloads and checks the official curl 8.24.0 for Windows. |
| `SessionLanePaths.ps1`, `SessionLaneState.ps1` | Shared by the others. |
