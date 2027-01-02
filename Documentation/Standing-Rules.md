# Standing rules for working on Curl

Rules Stewart has set for any Claude session that works on this repository, on any computer. `CLAUDE.md` wins where the two differ.
A new rule goes here, not only into the notes of the computer it was given on.

## Portability
- The repository can be cloned and worked on any computer, and any computer can be retired. Tools, rules, decisions and shift state
  live here or on GitHub. No fixed drive, user or folder names. Secrets stay out; how to make them again is written down.
- A new computer starts with `DarkFactory/SessionLanes/Initialize-Workstation.ps1`; an old one is given up after
  `DarkFactory/SessionLanes/Test-ReadyToRetire.ps1` says it is ready. See `DarkFactory/SessionLanes/README.md`.

## How work is run
- Every session starts by pulling, so it has whatever the last session or another computer pushed: `git fetch`, and when the checkout is
  behind its branch on GitHub, `git pull --ff-only` before any other work. Say so when that is not possible, and never discard a change
  to make it possible.
- Work the board, decide, and report afterwards. Ask first only for what `CLAUDE.md` lists: packages, metric thresholds and irreversible git.
- Work the board from the interactive session with subagents as lanes, not with console windows or terminal tabs. A long script runs as a
  background command of the session.
- At most seven lanes, and three heavy commands at once on a large computer (`Invoke-HeavyCommand.ps1`). Fewer when it slows down or
  memory use passes about 90%.
- Start no new lane while free memory is under 8 GB, and run one test or mutation run at a time per session
  (Chief of Staff, 2027-01-02). Do not stop another session's processes.
- Pick the cheapest model that does the job: Haiku for look-ups, Sonnet for routine work, Opus for design, security, cryptography and
  problems that resisted a first try.
- Product code changes need a task on the board. Configuration, documents and git work do not.
- Raise no permission prompt for `git merge`, and start scripts with `pwsh -NoProfile -File <literal path>`.
- Never delete with a wildcard, such as `rm *` or `Remove-Item` with a `*` (2026-12-24). List the exact items first, check that each may go,
  then delete them by full literal path, so that the permission check can see the command is safe. What cannot be named stays where it is.
- Lanes may run the curl they build, against test servers on the same computer only (2026-12-23). `LaneBrief.md` says how, without reading `bin/`.
- When a lane or a task that built something is finished, clear its build output (Chief of Staff, 2027-01-02):
  `pwsh -NoProfile -File <repos>/ohreallymedia/tools/Clear-BuildOutput.ps1 -Root <folder>`, where `<repos>` is the folder that holds the
  clone and `<folder>` is a folder in it, such as the clone's `.lanes` folder. It removes only ignored, untracked `bin`, `obj` and
  `TestResults` folders. Never run it while something is building there.

## This computer's Defender
- Never raise Windows Defender alerts without warning (Chief of Staff, 2027-01-01). Do not build, unpack, copy or scan here any file
  Defender detects, or a variant of one, unless Stewart has first been told which alerts will appear and has said yes. Use a container
  or a GitHub runner. Nobody clicks Allow or Restore on a quarantined item, and nobody changes Defender settings.

- No agent creates, moves or deletes the tools-off switch (`darkfactory\tools-off`), except a test in its own temporary folder
  (Chief of Staff, 2027-01-01).

## Git
- Never `git stash`: all worktrees share the stashes. Commit work in progress, or use a second worktree.
- Keep the main checkout clean. Edit code and file tasks in a worktree, and push task files within minutes.
- Merge, never rebase, when a branch holds a merge of `master` that is not pushed yet, and always on the `audit` branch: a rebase replays
  `master`'s commits as new ones.
- Before a merge, a tag or a publish, read the CI run again and go on only if its conclusion is exactly `success`. Look at the pull
  request's other checks too: a failed release check stops the release later.
- In Git Bash, `git show <rev>:<path>` can be rewritten into a wrong path. Use `git checkout <rev> -- <path>` or `git cat-file -p`.

## Telling Stewart
- Dates and times in Arizona time (UTC-7 all year).
- A status report has a small ASCII panel with the progress, and the board is published again before it (`Publish-LaneBoard.ps1`).
- Push every task move at once and publish the board whenever a lane starts, changes task or step, or stops: Stewart manages the work from
  that page, so it must always be accurate. While lanes run, the coordinator keeps `Publish-LaneBoard.ps1 -EveryMinutes 4` going in the background.

## Product
- Match curl's behaviour, never its speed, memory use or size.
- Where curl itself is plainly defective and Curl is right, do not copy the defect: add it to
  `Documentation/Known-Upstream-Curl-Defects.md`. In doubt, match curl.
- NuGet package names start with `Surly.`. Leave old published versions alone; the next release replaces them.
- Publish full releases, not previews: a numbered version has no hyphen (ADR-2041). `preview` is only the test build of `master`.
- The Gource video is 4K at most.

## In force for now
- macOS tests are switched off by the repository variable `SKIP_MACOS_TESTS` while GitHub is short of macOS machines (since
  2026-12-22). When its macOS jobs start promptly again, delete the variable, watch one full run and fix what it finds.
- The quality, conformance and truthfulness auditors run on Opus; Sonnet missed planted defects.
- A gap analysis on Windows needs a reference curl of exactly the target version: set `CURL_GAP_REFERENCE_CURL` to the `curl.exe` in
  the `ucrt64/bin` folder of the first PortableGit release that ships it, not to the one in `System32`.
