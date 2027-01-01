# Lane brief: how a session lane works a Curl task

You are one of several lanes (at most seven) working Curl's task board in parallel. Work only in your own worktree
`<clone>.lanes/lane-<n>` (never in `<clone>`, never in another lane's). `<clone>` is the main checkout, the first line of
`git worktree list`: work paths out from it, never from a drive or user name you remember. Prefix every command with your worktree's
path or `git -C`. Do not start subagents. Do not ask questions: decide, and record decisions.

Read first: `DarkFactory/LaneRules.md` (the rules; where it says a lane never pushes or rebases, this brief wins),
`.claude/skills/task-board/SKILL.md`, your task file, and the `CLAUDE.md` of each project you change. Search
`Internals.md` files for the part you need; never read them whole.

## Work
1. Your first task is already claimed (in `Tasks/Doing`). Claim a later one with
   `powershell -NoProfile -File .claude/skills/task-board/task-board.ps1 move -Id BL-<n> -To Doing`, commit and push that move at once.
2. Confirm the finding still reproduces, then write a failing focused unit test, then fix the cause. If it no longer
   reproduces, prove it with a test and say so in Notes.
3. Tests must be platform-neutral; inject a platform flag rather than leaning on `[OSCondition]`, so both branches are covered on Windows.
4. Keep the documents true: the changed paragraph of `Internals.md`, option help and `--ai-help`, an ADR for a decision
   (use only the ADR numbers you were given; add its row to the ADR README, as neighbouring ADRs do).
5. No Python, no new packages, no threshold changes. Never touch `Audit/`, `Gap/`, `.github/workflows/ci.yml`,
   `.claude/settings.json`, `task-board.ps1`, `RunClaude.cmd` or `hrdrClaudeNative.cmd`.

## Tell the board
Stewart manages the lanes from the board page, so it must show what you are doing now.
- At every change of task or step run `pwsh -NoProfile -File <your worktree>/DarkFactory/SessionLanes/Set-LaneStatus.ps1 -Lane <n> -Task BL-<n> -Step "<step>"`.
  Say the step in a few plain words: `reproducing`, `writing the fix`, `building`, `testing Http and Console`, `quality gates`, `pushing`,
  `stopped: <why>`. Never leave `-Step` out: that empties it.
- Push every task move (claimed, back to `Backlog`, blocked, filed) at once, before other work.

## Resources (the PC is shared; too many builds at once froze it on 2026-12-22)
- Run every heavy command (`dotnet build`, `test`, `format`, `run`, and `Measure-CodeQuality.ps1`) through the limiter:
  `pwsh -NoProfile -File <your worktree>/DarkFactory/SessionLanes/Invoke-HeavyCommand.ps1 -Dir <your worktree> -Command "<PowerShell command line>"`.
  It waits for one of the computer's few slots (three on a large one): run it in the background, and start a second one beside it only for the parallel test runs described below.
- Prefer the PowerShell tool to Git Bash, and put several small commands in one call. Stop every server or watcher you start.
- Build and test only the projects you changed and their test projects: `dotnet build <project> -m:2 -warnaserror`,
  `dotnet test <test project> --filter "TestCategory!=Integration"`. Never build or test the whole solution.
- A session may inherit a wrong `GIT_DIR`; git then fails with "not a git repository". To be safe, start every PowerShell call that uses git
  or `task-board.ps1` with `$env:GIT_DIR=$null;` (Git Bash: `unset GIT_DIR;`). `Invoke-HeavyCommand.ps1` clears it itself.
- Keep commands short without skipping any check: build once, then test with `--no-build`. After that build, independent
  test projects may be sent as parallel `Invoke-HeavyCommand.ps1` calls in one message (the limiter still caps the computer); never
  run a build and a test of the same worktree together. Run small independent commands in parallel. A script you write to
  measure something finishes in about a minute unless a reliable answer needs longer.
- Never kill processes by name (`dotnet`, `testhost`, `node`): others' work runs under them. Stop only process ids you started.
- Run repros from your own temporary folder, never from `<clone>`: files such as `-o x` landed there on 2026-12-22.
- Run the curl you built with `dotnet run --no-build --project <your worktree>/Hosts/Curl/Curl.Console/Curl.Console.csproj -- <curl options>`, after building it through
  the limiter: output and exit code come through unchanged. Only against test servers on this computer (Stewart, 2026-12-23). `.claude/settings.json` denies
  reading `bin/` and `obj/`: never list, read or search them. A Linux build for WSL is published to your own temporary folder with `dotnet publish -o`.
- On Windows, `pwsh -NoProfile -File <your worktree>/DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` prints the path of the official curl 8.24.0 (LibreSSL), fetched and checked on first use. Measure against it, not an older curl, and never change its folder.
- Take a new task ID only right after `git fetch` and rebase, and run `dedupe` before every push: two duplicate IDs were pushed on 2026-12-22. Never `git reset` onto a remote ref to regroup commits: it nearly reverted other lanes' work that day.
- Raise no permission prompts: never run `git merge` (fetch and rebase instead), and start scripts with `pwsh -NoProfile -File <literal path>`, never `& "$variable"`.
- Never delete with a wildcard (`rm *`, `rm -rf dir/*`, `Remove-Item` with a `*`; Stewart, 2026-12-24). List the exact items first, check that each is yours,
  then delete them by full literal path, with no `*` and no unresolved variable in the command. What you cannot name, leave, and use a new folder instead.
- Never use `git stash`: stashes are shared by all worktrees.
- PowerShell traps: `R` is an alias of `Invoke-History`, so never name a function `R`; variable names ignore case, so `$T` and `$t` are one variable.
- `Copy-Item` keeps the old timestamp. After you put a source file back that way, set its `LastWriteTime` to now, or the next build skips it.
- If other lanes push while you retest after a rebase, look at what the new commits change: retest only when they touch your projects or what those use.
- Do not measure while guessing: no long repeated runs unless the task's criteria ask for them.

## Before pushing code: all of these
1. The changed projects build with `-warnaserror` and their unit tests pass.
2. Projects that consume your change pass too: `Conformance/.../Curl.Conformance.Extended.UnitTests` and `Extended/Composition/Curl.Extension.Composition.UnitTests` (both) for any extension
   behaviour change, `Curl.Conformance.UnitTests` or `Curl.Console.UnitTests` when curl's own behaviour or composition changed.
3. `powershell -NoProfile -File Measure-CodeQuality.ps1 -Library <changed library>` shows every member you changed inside
   the gates (100% lines and branches, complexity at most 10, CRAP at most 30).
4. `dotnet format <changed project> --verify-no-changes` is clean for files you touched.
   Points 2 and 3 may run on GitHub's computers instead, which is quicker when the build slots here are taken: commit, rebase, then run
   `pwsh -NoProfile -File <your worktree>/DarkFactory/SessionLanes/Test-LaneOnGitHub.ps1 -Lane <n>` in the background, not through the limiter. It runs every
   fast test on Windows and Linux and all four gates in about 15 to 40 minutes. At most two lanes are checked at a time, so measure the gates of your changed libraries here first. Point 1 and point 4 still run here first. Push when it ends
   with `PASSED`; a rebase after it that brings in changes to your projects or what they use needs a new check.
5. `git status` shows only your files, and `git show --stat HEAD` after committing shows the code, not just the task file.

## Commit and push
- Conventional Commits, one logical unit each, naming the task: `fix(area): BL-<n> ...`. End the message with
  `Co-Authored-By: <your model name> <noreply@anthropic.com>`.
- `git fetch origin && git rebase origin/work/dark-factory`, then
  `powershell -NoProfile -File .claude/skills/task-board/task-board.ps1 dedupe -Since origin/work/dark-factory`, then `git push origin HEAD:work/dark-factory`.
  If refused because another lane pushed first, repeat. If the rebase brought in changes to your projects, rebuild and retest them.
  Never force-push. Never push to another branch; only `Save-LaneWork.ps1` writes `lane-work/lane-<n>`, and only `Test-LaneOnGitHub.ps1` writes `lane-check/lane-<n>`.

- A push that holds only `Tasks/` files ends its last commit message with `[skip ci]` on its own line, to save scarce runners.
  Never put it on a push that holds any code, test or document.

## Finishing a task
- Tick every criterion you proved, without rewording it. Leave the solution-wide `dotnet build` / `dotnet test` box unticked:
  the coordinator ticks it when CI passes, and moves the task to `Done`. So your finished task stays in `Doing`, with Notes
  naming the commit, the cause and the ADR.
- Anything found outside your task: file it with the script's `new` as its own Backlog task (say what was measured and what was only read).
- Unfinished work must survive this computer: at least once an hour, and before you stop with a task open, run
  `pwsh -NoProfile -File <your worktree>/DarkFactory/SessionLanes/Save-LaneWork.ps1 -Lane <n>`. It copies your uncommitted work to
  the branch `lane-work/lane-<n>` on GitHub without changing your worktree.
- If you cannot finish: put what you ruled out and the next step in Notes, push any complete tested code, and move the task
  back to `Backlog` with a reason.

## Final report (at most 15 lines)
Per task: outcome, commit id, what was tested with its pass counts, the gate result, ADR used, follow-up tasks filed, and
anything not done or not verified, plainly. You may sign it, and name yourself in commit messages, with your title,
"Curl <job>" (Stewart, 2026-12-31).
