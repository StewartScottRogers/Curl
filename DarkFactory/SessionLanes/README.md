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
- Before a session shift's merge into `master`: the review of what will be merged (ADR-0710), and its serious findings fixed. On
  2026-12-29 the review ran after the merge and the tag, so two faults it found went out in `v1.0.0`.
- When a CI run on `work/dark-factory` fails: within 30 minutes, a task or a commit that names the run's number and says who works on it.
- After a session shift's merge into `master`, without being reminded (Stewart, 2026-12-28), once the lanes are done:
  the audit if `Audit/Tools/Test-AuditDue.ps1` says one is due, then the gap analysis.

## Keep permission prompts away

`.claude/settings.json` asks Stewart before some commands, such as adding a package or a force push. The check reads the whole
shell command, texts included, and a prompt stops the lane until Stewart answers. So a lane edits a text that holds the words of
such a command with the Edit or Write tool, searches for it with Grep, and leaves the words out of shell commands, scripts made in
the shell and commit messages. The rules themselves stay.
## The lanes' logs
They are written to `<clone>.logs`, beside the clone and outside git, in the lines `Audit/Tools/Measure-FactoryProcess.ps1` reads.

- `Set-LaneStatus.ps1` writes `DarkFactory-<stamp>-L<n>.log`, one file for each stretch of lane `n`'s work: `claim` when the lane
  starts a task the log holds no open claim for, `step` for each other status, `stop` for `-Phase finished`.
- `Close-PassedTasks.ps1` writes `DarkFactory-<stamp>-L0.log`: `DONE`, `REQUEUE`, `BLOCKED` or `PARKED` for each claimed task
  the board now shows as ended. A task it did not close itself gets the time it was seen, not the time it was moved.
- No title, step text, prompt or name is written. A session lane keeps no record of its tokens or cost: each claim says
  `tokens=unknown cost=unknown`, and the measurement's 0 for them means unknown.

## When GitHub's Mac jobs back up
Only the newest build has to finish its Mac jobs (Stewart, 2026-12-28).
1. It applies when Mac jobs of more than one of our builds are queued and the newest build covers the same code or newer code.
2. CI must have passed on Windows and Linux for that exact commit, and no job of the older builds may have failed. If one failed, stop and tell Stewart.
3. Cancel the older builds, so that the newest gets the Macs first. If one was the `preview` build, start it again after the release.
4. The newest build must pass all of its own Mac jobs before anything is published.
5. Merges and tags need the same approval as before. Once Stewart has approved a tag, it does not wait for the `preview` build.

## Scripts
| Script | What it does |
|---|---|
| `Invoke-HeavyCommand.ps1` | Runs a build or test when one of the computer's slots is free. `CURL_HEAVY_SLOTS` sets how many. |
| `Set-LaneStatus.ps1` | Records what a lane is doing, writes the lane's log and publishes the board. |
| `Publish-LaneBoard.ps1` | Publishes the lanes' state to the `board` branch. |
| `Wait-CiRun.ps1` | Waits until a CI run passes or has a failed job. |
| `Test-LaneOnGitHub.ps1` | Has GitHub's computers run the full CI workflow on a lane's committed work before it is pushed. |
| `Close-PassedTasks.ps1` | Moves tasks to `Done` when a fully green run contains their code and their criteria are ticked. |
| `Save-LaneWork.ps1` | Copies a lane's unfinished work to GitHub. |
| `Initialize-Workstation.ps1` | Checks a new computer and makes the lane worktrees. |
| `Test-ReadyToRetire.ps1` | Lists what would be lost if this computer were given up. |
| `Get-ReferenceCurl.ps1` | Downloads and checks the official curl 8.24.0 for Windows. |
| `SessionLanePaths.ps1`, `SessionLaneState.ps1`, `SessionLaneLog.ps1` | Shared by the others. |
