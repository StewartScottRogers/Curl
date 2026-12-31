---
name: dark-factory
description: How the dark factory runs - starting, restarting, stopping and pacing a shift, lanes, token limits, model choice, CI watch and audio. Use before running RunDarkFactory, changing RunDarkFactory.ps1 or DarkFactory/, or answering a question about a shift.
---
# Operate the dark factory

On Linux and macOS a shift runs with `RunDarkFactory.sh` (PowerShell 7, `pwsh`, required), and
`.github/workflows/dark-factory-unix.yml` runs the factory's `-Test*` self-tests under `pwsh` on both (BL-3923).
`RunDarkFactory.cmd` works the board unattended: each ready task goes to a headless
`/task-run`, and anything that needs Stewart ends in `Blocked` with an alarm at the end
of the shift. Its code is `RunDarkFactory.ps1` (the help, the parameters and a loader) and
one file per area under `DarkFactory/` (claims, integration, CI watch, lane pacing and so
on), which the loader dot-sources in a fixed order (BL-2988); a factory task names the area
files it changes in `touches`. `-Lanes N` runs N tasks at once, each in its own git worktree beside the
checkout (`<repo>.lanes\lane-<n>`); the board never gives two lanes tasks whose
`touches` overlap, and each lane rebases, rebuilds, tests and pushes its own work, one
lane at a time. Under that integrate lock a lane builds the whole solution but runs only the
fast tests of the test projects its commits can affect (all of them when a shared build
file or a `.csproj` changes), and it resolves a rebase conflict with the lock released;
CI still runs every test on Windows, Linux and macOS (BL-2967, ADR-0743). `-Lanes Auto` sizes the shift itself to the measured burn rate, the board's parallel
capacity and the machine's cap - straight up to its unpaced lanes, then one lane at a
time above them, and straight down when a limit falls - so
it suits whichever Claude plan is in use. Running out of tokens is not a stall: the shift announces it with the
reset time, waits (the wait does not count against `-Hours`), warns a minute before the
new session and reruns the cut-off task. See the script's header for the details.

Work runs as parallel as it can (Stewart, 2026-10-21: "always function in a highly
parallel fashion"). `-Lanes Auto` adds its first `-UnpacedLanes` (3) lanes without
reading the burn rate; a task's `touches` names files or narrow subfolders, never a whole
project it only adds to; new cases, stand-ins and handlers go in one file each that
registers itself, not in a central switch or test class; and a file many tasks touch is
split as its own High task rather than waited on (`task-board.ps1 hotspots`). A
registration table that tasks only add lines to is kept one entry per line, marked
`merge=union` in `.gitattributes` and listed in `Tasks/SharedListFiles.txt`, so tasks
that each add to it do not count as overlapping. An
interactive session sends independent steps as parallel tool calls or subagents.

Claude starts no shift unless Stewart asks for one (2026-12-02: session subagents instead,
`DarkFactory/SessionLanes/README.md`). When Claude starts a shift it always passes `-NewTab`, e.g.
`RunDarkFactory.cmd -NewTab -Lanes Auto -Continuous`; `-Continuous` makes a shift that
ends with work still ready start the next one itself. A shift ends before the tokens run
out: once 85% of the 5-hour window (`-StopAtUsage`) or 97% of the weekly window
(`-StopAtWeeklyUsage`) is used, lanes claim
nothing new, finish what they hold and push; the next shift waits for a fresh 5-hour
window, or for the weekly reset when the week is used up, with a notice rather than the
alarm. `-Lanes Auto` paces lanes to the 5-hour window only; `-WeeklyPace` also spreads
the weekly budget evenly to its reset (ADR-0130, BL-806). Lane runs load
`DarkFactory/LaneRules.md` in place of the root `CLAUDE.md`, with no user-level settings, plugins or
MCP servers and a `-MaxRunTurns` turn cap, so a rule a lane needs goes in both files
(BL-3001). A task is claimed at most twice (ADR-1155): a split for size defers the task
and files every part of it, the rest included, as new tasks, and a task that reaches the
turn cap or is sent back to `Backlog` a second time gets the bounded split run instead of
a third claim. The factory picks the Claude
model per task - a task's front-matter `model:` wins, else sonnet for every first run and
opus only for a retry after a run came back (Stewart, 2026-11-11: dial the models back and
up only when there are problems; ADR-1239) - and `-Model` forces
one model for every task (BL-1705). Inside herdr (`HERDR_ENV=1`) that opens the shift
and each of its lanes as herdr tabs in the current workspace; outside herdr, as console
windows. Never start one with `Start-Process` or a bare background command: Stewart
watches shifts in herdr. Stop a shift by closing its tabs (or killing its process tree).
Leave its tasks in `Doing` and its lane worktrees as they are: the next shift adopts each
stopped lane and resumes its task from the work in place. To restart a running shift,
run `RunDarkFactory.cmd -Restart` (in the background: it waits for each lane to finish
any claim or integration). It stops that shift lane by lane and starts the next one with
the same arguments; never hand-kill the processes for a restart. While a shift runs, its
coordinator restarts any lane whose process dies, and lanes wait out the usage limit and
carry on when tokens return - nobody needs to restart them. The lanes' heartbeats are
published as `status.json` on the `board` branch every `-HeartbeatMinutes` (default 3)
for the live board page.

Lanes test only on Windows, so the coordinator of a lane shift watches CI for them
(BL-987): on each heartbeat it reads the finished `CI` runs on the shift's branch (and the
failed jobs of the one still running, ADR-0811)
(a cancelled one is read only for a job that ran into its timeout-minutes, whose hang is filed, ADR-1173) and, for every new failing test or build error in
`gh run view <id> --log-failed`, files and pushes a High task - "Fix CI failure <test> on
Linux and macOS", or "Fix flaky CI test <test> ..." for one that failed once between
passing runs - with the run, platforms, first failing commit, error message and the test's
project and library as `touches`. A test a live task already names is not filed again.
A CI fix goes first (ADR-1158): a lane's claim takes a ready one before anything `next`
offers, even over a task in Doing that holds its files, and its run never sends it back to
wait for that task; a lane's requeue of one keeps no other lane from it; with every lane
busy for 2 minutes the coordinator adds a lane for it; and its integration waits for the
integrate lock ahead of ordinary work.

Every session, lanes included, whispers milestones to Stewart through the PostToolUse hook
`.claude/hooks/whisper-milestone.ps1`: a task moved to Done, a CI failure filed, a commit
made, a branch deleted - quietly, in Windows' Zira voice, one phrase at a time. The same
script, run by `task-board.ps1`, whispers the Backlog's depth ("Backlog depth, 63.") a minute
after a move takes a task out of `Backlog`, once per burst of moves (BL-1182). All of it is silent while `%LOCALAPPDATA%\Curl\audio-off` exists (BL-1317), and so are the dark factory's alarm, chimes and spoken notices: `RunDarkFactory.ps1` checks the file at each sound, so it reaches a shift already running, shows the alarm and notices on screen only and never touches the volume (BL-1456). `-QuietAlarm` is then not needed; it silences a shift the same way whether or not the file exists.
