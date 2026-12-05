---
name: task-board
description: Rules and tooling for Curl's task board — the Tasks shared project, where each task is one Markdown file and its folder is its status (Backlog, Doing, Blocked, Deferred, Done, with timestamped archive folders under Done). Use whenever creating, claiming, moving, blocking, deferring, completing or archiving a task, when asked what to work on next, or before editing anything under Tasks/.
---
# Task board

## The model

- One task is one file: `Tasks/<State>/BL-###-<slug>.md`.
- **The folder is the status.** There is no status field; never add one.
- IDs run `BL-000`, `BL-001`, … in one sequence across the whole board, archives
  included. Never reused, never renumbered. Allocate them with the script (`new` or
  `next-id`); never count by hand.
- The `README.md` in each folder is not a task. The script only reads `BL-*.md`.

## Front matter

| Field | Values | Meaning |
| --- | --- | --- |
| `id` | `BL-###` | Matches the file name. |
| `title` | text | Imperative, one line. |
| `priority` | `High`, `Normal`, `Low` | `/task-run` takes ready tasks by priority, then lowest ID. |
| `assignee` | `Claude`, `Stewart` | `Stewart` means a decision or action only he can take. Claude never claims one. |
| `pipeline` | `feature`, `protocol`, `docs`, `direct` | How `/task-run` delivers it (below). |
| `depends-on` | `[BL-###, …]` | Tasks that must be in `Done` or its archive before this one can start. |
| `touches` | `[path, …]` | Every project folder, folder or file the task will change, e.g. `[Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]`. Two tasks whose `touches` overlap never run at the same time. Empty or `*` means it may change anything, so it runs alone. |
| `lane` | `yes`, `no` (optional; absent means `yes`) | `no` means interactive only (as does any audit path in `touches`): `next` never offers the task and `capacity` never counts it, so no dark factory lane claims it. An interactive session still runs it by naming it, `/task-run BL-###`, and `move -To Doing` accepts it. Written by `new -NoLane`, on the line after `touches`. |
| `model` | `haiku`, `sonnet`, `opus` (optional; absent means the factory's rule chooses) | The Claude model a dark factory run of the task uses; read by the dark factory (`DarkFactory/ModelChoice.ps1`), not by this script. It wins over the factory's rule (sonnet for every first run, opus only for a retry after a run came back, ADR-1239; the rule never picks haiku), so set `model: opus` on a task known to need it from the start, and only `-Model` other than `auto` overrides it. Any other value is ignored with a trace warning. Added by hand, on the line after `touches` (BL-1705). |
| `requirement` | requirement ID or `none` | From `Documentation/Product/Requirements.md`. |
| `created` | `yyyy-MM-dd` | Set by the script. |
| `completed` | `yyyy-MM-dd` | Set by the script when the task moves to `Done`. |

| Pipeline | Delivered by |
| --- | --- |
| `feature` | The `/feature` stages: plan, tests first, implement, verify, review, conformance, document. |
| `protocol` | The `/protocol` stages for the scheme the task names. |
| `docs` | `align-and-document`: names aligned with behaviour, XML doc comments, READMEs, wiki, glossary, requirements and ADRs. Never a behaviour change; renames and doc comments may touch `.cs` files, so the `verify` skill runs after. |
| `direct` | A small mechanical change made in the session (configuration, scripts, solution file), then the `verify` skill. |

## Body

Sections in this order: `Goal`, `Context`, `Acceptance criteria`, `Notes`, `Log`.
`Log` is always last and append-only: one line per event, absolute dates. The script
appends to it, so hand-written entries go there too, never above it.

## What makes a good task

- **Sized for one `/task-run`.** One pipeline run; for code, ideally one library and
  its `.UnitTests` twin. If the goal needs "and then", split it.
- **Ready means a stranger could finish it** without asking a question.
- **Acceptance criteria are checkable from the repository**: a named test that passes,
  a command and its expected result, the `CurlExitCode` a failure returns, output
  bytes that match upstream curl for a named case, a document section that states X.
  "Works correctly" is not a criterion.
- **Dependencies are explicit** and never circular.
- **`touches` is exact and small.** It is what lets dark factory lanes run tasks in
  parallel. Name files or narrow subfolders, never a whole project folder when the task only adds files in one area, and give sibling tasks in a new project disjoint subfolders (Stewart, 2026-10-21: always run highly parallel); design new code so each case or handler is its own self-registering file, not a branch in a shared file; list a
  shared file (`Curl.slnx`, `Directory.Build.props`, `Documentation/Product/Requirements.md`)
  by path when the task edits it. A task that changes a shared contract
  (`Curl.Protocol.Abstractions.UnitLibrary`) touches it and so runs apart from every
  protocol task, which is the intent: contracts land first, then the protocols fan out.
  Shared list files are the one exception: the upstream case ratchet,
  `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`, plus every path listed in
  `Tasks/SharedListFiles.txt` (repo-relative, forward slashes, one per line, `#` comments;
  a `*` matches any characters except `/`, e.g. `Project/Table.*.cs`). List such a file in
  `touches` when the task adds or removes lines, but it makes no overlap, so tasks that each
  add one line run in parallel. A file goes in `SharedListFiles.txt` only if it is one entry
  per line, order-free, and `.gitattributes` marks it `merge=union`; `/task-check` warns
  about an entry with no `merge=union` line (ADR-0689).
- **Decisions are Claude's, with two exceptions.** Design and behaviour questions are
  delegated to Claude (root `CLAUDE.md`, "Decisions"): file one as a `docs` task assigned
  to `Claude` that decides and records an ADR. Only a new package or a threshold change
  is filed assigned to `Stewart`. Either way, the work that waits on it depends on it.

## States

| State | Means | Moves to |
| --- | --- | --- |
| `Backlog` | Defined and waiting. | `Doing`, `Blocked`, `Deferred` |
| `Doing` | Claimed by an active run. | `Done`, `Blocked`, `Deferred`, `Backlog` |
| `Blocked` | Wants to proceed and cannot. | `Backlog`, `Doing`, `Deferred` |
| `Deferred` | Chosen not to do now. | `Backlog` |
| `Done` | Finished. | Archive only. Reopening finished work is a new task. |

**Blocked or Deferred?** Blocked means you would continue if one thing changed, so
name that thing and who can change it. Deferred means nobody wants it now, so say why
and when to look again.

## The script — the only way tasks move

```
powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/task-board/task-board.ps1 <command> [options]
```

| Command | Options | Does |
| --- | --- | --- |
| `status` | | Every state, with each Backlog task marked ready (and its queue position, which counts only lane-eligible tasks), ready but interactive only (`lane: no`), waiting on named tasks, or needing Stewart. |
| `next` | `-Skip BL-001,BL-002` | The task `/task-run` takes next: highest priority, then the one the most unfinished tasks wait on, then the narrowest `touches` (the fewest whole project folders, ADR-0694), then lowest ID, skipping any whose `touches` overlap a task in `Doing`, any marked `lane: no`, and any **held back**: a ready task that overlaps a task in `Doing` is waiting and reserves its `touches`, so a lower task that overlaps it does not start ahead of it even when that lower task overlaps nothing in `Doing` (BL-1041; otherwise smaller tasks on the same projects keep a large one from ever starting). Only a wait on a lane-eligible `Doing` task reserves: a task waiting on an interactive-only one (a `lane: no` or audit-path task, which only a session finishes) reserves nothing, so it never idles the lanes (AF-0220). Prints `No task is ready.`, or `No task can start yet: …` when every ready task waits on work in progress or is held back. `status` marks a held-back task `held back behind BL-###`. |
| `capacity` | | How many tasks the board could have running at once right now, as one line parseable with `^Capacity (\d+):`: the tasks in `Doing`, plus the ready tasks that could start beside them, picked greedily in `next` order so no two overlap in `touches` (so `lane: no` tasks and held-back tasks never count). E.g. `Capacity 7: 3 in Doing, 4 more can start (BL-499, BL-503, BL-504, BL-506).` The dark factory's `-Lanes Auto` caps its lane count with it. |
| `hotspots` | `-Min N` (default 5) | The paths that serialise the board, since tasks whose `touches` overlap never run at once: for every path in the `touches` of an unfinished, lane-eligible task (`Backlog`, `Doing`, `Blocked`; never `lane: no` or audit-path tasks, never a shared list file (the ratchet or a `Tasks/SharedListFiles.txt` entry), never `*` itself), the tasks whose `touches` cover it: name it, a folder that holds it, or `*`. A task that names only something beneath it does not count, so every task counted for a path overlaps every other one there, and a folder is listed only when that many tasks name it or a folder above it. One line per path at least `-Min` tasks touch, most first, then by path, IDs ascending, e.g. `Hotspot 7 Curl.Engine.UnitLibrary: BL-101, BL-104, BL-120, BL-131, BL-140, BL-152, BL-160`; or `No hotspots.`. Always exits 0. This format is a contract: `RunDarkFactory.ps1`'s coordinator parses it, and `task-admin.ps1 check` prints the lines as warnings. |
| `next-id` | | The next free ID. |
| `new` | `-Title` (required), `-Priority`, `-Assignee`, `-Pipeline`, `-DependsOn BL-001,BL-002`, `-Touches`, `-Requirement`, `-NoLane` | Creates the task in `Backlog` from `TASK-TEMPLATE.md` and prints its path. `-NoLane` writes `lane: no`, making it interactive only. Fill in the body with an edit afterwards. |
| `move` | `-Id`, `-To`, `-Reason` | Validates the transition, appends the `Log` line, and moves the file. `-Reason` is required for every destination except `Doing`. A move out of `Backlog` also has `.claude/hooks/whisper-milestone.ps1` whisper the Backlog's depth ("Curl. Backlog depth, 63.", the `BL-*.md` files left in `Tasks/Backlog`, after two silent seconds so it is heard apart from any other phrase; only the real board speaks, never a scratch or test copy, BL-1190) a minute later, detached so the move never waits; a burst of moves across lanes gives one phrase with the latest depth, and it is silent off Windows and when `CI` is set (BL-1182). |
| `dedupe` | `-Since <git ref>` | Renumbers tasks that share an ID: files present at the ref keep it, the rest get the next free IDs, and the old ID is rewritten in Markdown changed since the ref. Archived tasks are compared too but never renumbered: a live task that shares its ID with an archived one always gets a new ID, because another session can archive its copy while this one files a new task with the same ID (BL-2521). `status` warns only about a shared ID with a live task in it. Parallel lanes number tasks from their own copy of the board, so each lane runs this after rebasing, before it pushes. |
| `archive` | `-OlderThanDays` (default 7; 0 for all), or `-WhenDoneIsLong` | Moves finished tasks into `Done/<yyyy-MM-dd>/`, one folder per day: a later archive the same day adds to that day's folder. `-WhenDoneIsLong` moves all of them, but only once `Done` holds more than 20, so Stewart can always read `Done` at a glance. Each dark factory lane runs it while integrating; an interactive session runs it after moving a task to `Done`. |

The script refuses:

- moves the table above does not allow
- claiming a task assigned to Stewart, or one whose dependencies are not done
- moving to `Done` while any `- [ ]` box is unticked
- moving to `Done` a task whose acceptance criteria were reworded, added or removed since
  it was claimed (BL-2488): `move -To Doing` writes one 8-digit SHA-256 fingerprint per
  criterion on its Log line (`Criteria at claim: ...`), with ticks ignored and whitespace
  collapsed, and the move to `Done` names each criterion that no longer matches. To change
  criteria, move the task to `Backlog`, edit them there and claim it again; a criterion that
  cannot be met sends the task to `Blocked`. A task claimed before BL-2488 has no snapshot
  and is not checked. `Test-TaskBoardCriteria.ps1` beside the script tests this on a
  scratch board.
- touching an archived task
- acting on an ID that names more than one live task (run `dedupe` first)
- inside a dark factory shift only (`CURL_DARK_FACTORY_LANE` set, BL-995): filing with
  `new` a task whose `touches` name an audit path, unless `-NoLane` is given; and
  claiming with `move -To Doing` a task that is interactive only

An **audit path** belongs to the audit office (ADR-0267) or the gap analysis office
(ADR-0433), outside the factory's reach: `Audit`, anything under `Audit/`, an auditor agent
`.claude/agents/audit-*`, `Gap`, anything under `Gap/`, a gap analyst agent
`.claude/agents/gap-*`, or one of the guard files that protect them -
`.claude/hooks/guard-audit-paths.ps1`,
`.claude/settings.json`, `.github/workflows/ci.yml` and
`.claude/skills/task-board/task-board.ps1` - in any letter case. The guard files are the
ones CI's audit guard (`Audit/Guard/Test-AuditPathsUntouched.ps1`) fails the factory's
branch for changing, so a lane must never be given one (BL-1209); that script's
`-SelfTest` fails if this script's list misses any. A task is **interactive only** when it says `lane: no` or any of its
`touches` is an audit path; `next` and `capacity` never offer it to anyone, and
`status` shows it as interactive only. A folder that holds an audit path or guard file -
`.claude`, `.claude/skills`, `.claude/agents`, `.github`, `.github/workflows` and the like - is
one too, since such a touch lets a lane reach them (BL-1876); `*` is not. The PreToolUse hook
(BL-997) also refuses a lane's Edit or Write of a guard file, and CI (BL-998) catches the rest.
Interactive sessions, where the variable is absent, are never refused any of this.

Do not work around a refusal. It is telling you something about the task.

Never move a task with `Move-Item`, `git mv` or an editor. The script is what keeps
the log and dates honest.

## Claiming and finishing

1. Claim with `move -To Doing` before the first edit of any other file. If the move
   fails because the task is no longer in `Backlog`, someone else has it; take
   another.
2. One task in `Doing` per session. A dark factory lane is a session: with `-Lanes 4`
   up to four tasks are in `Doing` at once, never two whose `touches` overlap, and the
   shift claims each one before its run starts.
3. Tick each acceptance box in the file as you verify it, and only after running its
   check: a box about the build or the tests means running them, even when only text
   files changed. Never reword, delete or split a criterion during a run; the script
   refuses the move to `Done` if you do. Move to `Done` only when every box is ticked and
   every pipeline gate is green, with a one-line `-Reason` saying what now works.
4. If you cannot finish, move to `Blocked` with the blocker and who can clear it. If
   the blocker is itself work, have `task-planner` file it and add it to this task's
   `depends-on`.
5. Follow-up work you discover becomes new tasks. Never widen the task you are on.
6. A task never stays in `Doing` after the run ends.

## Never

- Edit anything inside `Tasks/Done/<timestamp>/`.
- Delete a task file. Unwanted work goes to `Deferred` with its reason.
- Reuse or renumber an ID, or add a status field.
- Claim a task assigned to Stewart.
- Track work anywhere else. `Documentation/Planning/Backlog.md` is retired.
