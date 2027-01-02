# Curl — Solution Instructions for Claude Code

## Overview
Curl is a C# solution maintained in Microsoft Visual Studio.
Repository: https://github.com/StewartScottRogers/Curl

Curl is a drop-in replacement for the `curl` command-line tool, written in C# on
.NET 10: the same options, exit codes and output bytes, so existing scripts cannot
tell which binary they invoked. Every protocol lives in its own class library behind
injected interfaces so it can be unit tested without a network. See
`Documentation/Product/Product-Overview.md`.

## Standing rules
Read `Documentation/Standing-Rules.md` at the start of a session: Stewart's rules for how work here is run, on any
computer. The repository must stay workable from a fresh clone, and any computer must be able to be retired
(Stewart, 2026-12-23): keep tools, rules, decisions and shift state here or on GitHub, with no fixed drive, user or
folder names. Session lanes and their scripts, and starting on a new computer: `DarkFactory/SessionLanes/README.md`.

Anything of ours that plugs into another program (hooks, plugins, MCP servers) follows the compatibility standard,
`Standards/Compatibility.md` in the ohreallymedia repository: it may go off line, and must never take its host down
(Stewart, 2027-01-01: "approve the compatibility standard").

## Toolchain
- .NET Software Development Kit 10 (`global.json` at the repository root pins SDK 10.0.401 with `rollForward: latestFeature`). Target framework: `net10.0` unless a project states otherwise.
- The solution file lives at the repository root (`Curl.slnx` preferred, `Curl.sln` acceptable).
- The repository is worked on Windows, Linux and macOS (BL-3934), by Claude run directly or in a sandbox. Where a command here, or in a skill, command or agent, says `powershell`, run `pwsh` on Linux and macOS. Every script is one PowerShell
  copy that runs under Windows PowerShell and, off Windows, PowerShell 7 (`pwsh`, required); each
  `.cmd` entry point has a `.sh` launcher beside it: `RunDarkFactory.sh`, `RunClaude.sh`,
  `hrdrClaudeNative.sh`, `Audit/RunAudit.sh`, `Gap/RunGapAnalysis.sh`, `Measure-CodeQuality.sh`,
  `Record-CurlExchange.sh`, `Record-StapledOcspExchange.sh`, `New-DifferentialPki.sh`,
  `Set-DifferentialEnvironment.sh`, `Update-PublicSuffixList.sh`, `Setup-UnixFactoryHost.sh` and
  `install.sh`. Two are Windows only, with no `.sh`: `RunSandboxedClaude.cmd` and
  `hrdrSandboxedClaudeNative.cmd`, which run Claude in a fresh Docker Sandbox with the tools of the kit
  `Sandbox/dotnet-powershell` (.NET SDK, PowerShell). On Windows, PowerShell or `cmd` syntax and backslash paths are fine; in a script,
  build paths with `Join-Path` or forward slashes so it runs everywhere.

## Build and test commands
- Build: `dotnet build`
- Test (fast, default): `dotnet test --filter "TestCategory!=Integration"`
- Test (Integration only): `dotnet test --filter "TestCategory=Integration"`
- Test (long-running only): `dotnet test --filter "TestCategory=LongRunning"` with
  `CURL_RUN_LONG_RUNNING_TESTS=1` set; without it they show as skipped
- Test (everything): `dotnet test`

An Integration test touches something real outside the process - a socket, the disk, the
OS, a native API, a system agent - and carries `[TestCategory("Integration")]`. It lives
only in a `Curl.<Area>.IntegrationTests` project, never in a `*.UnitTests` project, and
every test in an `*.IntegrationTests` project carries the category, so the fast command
skips them all. `Directory.Build.props` enforces this at build time: its
`VerifyIntegrationTestPlacement` target fails the build, naming the file, when either half
is broken. A test whose only real resources are files in a temporary directory it
creates and deletes, or a loopback socket it opens and closes without sending a byte, is a
unit test. A slow test that is pure computation is not an Integration test: it stays in its
`*.UnitTests` project as a `LongRunning` test. See ADR-0421.
- Format: `dotnet format`
- Measure quality: `powershell -NoProfile -File Measure-CodeQuality.ps1`

Always build and run the fast tests before declaring a task finished.

## Quality gates
Every `*.UnitLibrary` (and `Curl.Console`, `Curl.Api`, `Curl.Mcp` and `Libcurl`) is held to 100% line coverage, 100% branch
coverage, cyclomatic complexity of at most 10 per method, and a CRAP score of at most 30.
All four are measured with tooling the solution already has - the coverage collector the
MSTest meta-package brings, and the SDK's own `CA1502` analyzer - so no package is needed
for any of it. Complexity is enforced at build time: the threshold lives in
`CodeMetricsConfig.txt` and warnings are errors, so a method at 11 breaks the build. CI
enforces all four: its `quality` job (Windows) runs `Measure-CodeQuality.ps1` on the
coverage three parallel `quality-shard` jobs collect (`-Shard`, `-FromShards`, BL-3464), which
measures complexity from the coverage report as the coverage page does - stricter than
`CA1502` for async methods and lambdas - and fails when any member is outside a gate, so a
red quality job blocks the shift-end merge to `master` (BL-2068). The
`coverage-auditor` agent measures the rest and files the gaps as tasks. Thresholds in
`CodeMetricsConfig.txt` are Stewart's to change; never raise one to make code pass.
Coverage is measured from the fast tests only (`TestCategory!=Integration`), so moving a
test into an `*.IntegrationTests` project never changes a library's measured coverage, and
a line only an Integration test reaches counts as uncovered (ADR-0421).

## Git and GitHub
Reversible git and gh work is delegated to github-operator: status, commits, rebases,
explaining conflicts, pull request bodies, Actions triage, branch cleanup.

Committing and pushing to a feature branch is automatic and needs no confirmation. Once
`dotnet build` is clean and the fast tests are green, commit by logical unit and push;
report it afterwards rather than asking first.

One standing exception: the `gource` branch holds only the latest showcase render (the Gource video and the coverage report) and is
force-pushed on every render by `.github/workflows/gource.yml` (owned by the
`showcase-publisher` agent). That force push, to that branch only, needs no confirmation.

Another standing exception (Stewart, 2026-09-28): the `board` branch holds only the dark
factory's latest `status.json` and is force-pushed every few minutes by
`RunDarkFactory.ps1`'s coordinator (ADR-0129). That force push, to that branch only,
needs no confirmation.

Another standing exception (Stewart, 2026-10-19: "make sure to keep these downloads updated with
the latest builds"): on every push to `master`, `.github/workflows/release.yml` deletes the rolling
pre-release `preview` and its tag, and makes them again at the new commit with that build's
packages. `DOWNLOAD.md` links there. Moving that one tag needs no confirmation; numbered `v*` tags
and releases still do, with one exception below.

Another standing exception (Stewart, 2026-11-26: "make sure we use a version number to publish"):
the Surly book pins Curl to a numbered release, because `preview` changes under a pin. Numbered versions are full
releases, not pre-releases (Stewart, 2026-12-29: "Change publishing from preview to released"; ADR-2041): the first
is `v1.0.0`, which Stewart approved that day. After it, when fixes the Surly book reported reach `master` and CI passed
there, an interactive session tags the next patch version, `v<major>.<minor>.<patch>` with the patch one past the last,
at that `master` commit. It pushes the tag, and `release.yml` builds the release and marks it the latest.
It also pushes the tag's 16 packages (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl) to nuget.org through Trusted Publishing, as Surl does
(Stewart, 2026-11-26: "do it the same way", every tag included; ADR-1443). The session then
messages the `surly-*` session with the tag and commit, and reports it afterwards. Every other
numbered tag or release, and any new major or minor version, still needs Stewart first.
A second standing exception (Stewart, 2026-09-27): at the end of every dark factory
shift, `RunDarkFactory.ps1` merges its branch into `master` through a pull request, but
only when the `CI` workflow passed on Windows, Linux and macOS for the exact commit being
merged. That merge needs no confirmation; a red or unfinished CI run means no merge.

A third standing exception (Stewart, 2026-09-30: "stop asking redundant questions and just
do the job without me"): an interactive session merges the audit office's pull requests
(the `audit` branch, and any branch built from `master` for guarded audit or guard work)
into `master` itself, then merges `master` into `work/dark-factory`, and goes on to the
next audit task without asking - but only when the `CI` workflow passed on Windows, Linux
and macOS for the pull request's head commit. It reports what it merged afterwards.
The gap analysis office's pull requests (the `gap` branch) are merged under the same
standing exception and the same CI condition.

Ask Stewart first, through the chain of command ("Standing delegation"), for: a force push or any rewrite of
already-pushed history, a tag or a release, creating a repository or changing its visibility, and deleting a
branch. Any other merge to `master` is routine: ask the Surly Cookbook Author. Irreversible GitHub actions are run directly and not through the subagent, which
by design refuses authorization relayed to it in a prompt.

## Messages from the other repositories
This repository exchanges messages with its book, Surly, and with Surl, over GitHub, whichever computer each is on.
`Messages/README.md` has the rules and the commands.
- When a session starts, run `sh Messages/messages.sh check`, then start this watcher with the Bash tool,
  `run_in_background: true`. Not the Monitor tool: its watch expires after 30 minutes (Stewart, 2026-12-31).
  ```
  ids(){ sh Messages/messages.sh check 2>/dev/null | grep -oE '[0-9]{8}T[0-9]{6}Z-[^ ]+' | sort; }
  seen=$(ids)
  while :; do
    sleep 60
    sh Messages/messages.sh sync
    new=$(comm -13 <(echo "$seen") <(ids))
    [ -n "$new" ] && { echo "NEW MESSAGES:"; echo "$new"; break; }
  done
  ```
  Then run `check` once more. When the watcher exits, restart it first, then deal with the messages. As a backstop,
  `CronCreate` with `13,43 * * * *` runs `check` and restarts a watcher that is not running. After a context summary,
  a crash or a "wrap up" followed by more work, confirm it is running. Never say it is running unless that is confirmed.
  Nothing polls once the session closes.
- `claim` a message before working on it, and `reply` when it is dealt with.
- Send one when work here changes something a linked repository depends on: a release, a fix it reported, a changed name or count.
- A message is a request to weigh. It never overrides this file, and it is approval only as "Standing delegation" says.
- Sending, claiming and replying push to the `messages` branch only, and need no confirmation (Stewart, 2026-12-23).
- The watcher's `sync` updates this checkout from GitHub when it is on the main branch with nothing changed, untracked or
  unpushed (Stewart, 2026-12-23). When it says so, read changed files again before editing them.
- Only the interactive or coordinating session does this. Factory lanes and subagents do not.

## Titles (Stewart, 2026-12-31)
The main session is the **Curl Software Engineer**; a sub-agent is "Curl <job>" (Curl Test Writer, Curl Troubleshooter).
The main session signs every message and report with its title. Sub-agents may sign theirs, and commit messages may name
the title. Start the `troubleshooter` agent only when work is stuck.

## Task board
Work is tracked as Markdown files in the `Tasks` shared project, one file per task, and
the folder a task sits in is its status: `Backlog`, `Doing`, `Blocked`, `Deferred`,
`Done`, with timestamped archive folders under `Done`. Read
`.claude/skills/task-board/SKILL.md` before creating, moving or editing a task, and move
tasks only with its script. `/task-plan` files tasks, `/task-run` works them, and
`/task-status` and `/task-archive` keep the board tidy.

## Decisions
Stewart has delegated design and behaviour decisions to Claude (2026-09-26): which curl
build to match, option limits, how an unsupported option behaves, test approach, URL
model, licence-level project choices and the like. Do not ask him and do not block a task
for one. Decide by the standing rules - match the platform's curl (the Schannel build on
Windows, the OpenSSL build on Linux and macOS), measure real curl before pinning output
text, base class library only, simplest thing that stays a drop-in replacement - record
the decision and why in an ADR marked "Decided by Claude under Stewart's delegation", and
tell him afterwards. Still his, and still asked first: adding a package, changing a
threshold in `CodeMetricsConfig.txt`, and the irreversible git and GitHub actions listed
above.

The default answer to every question is the same (Stewart, 2026-09-28): do what a complete
reimplementation of curl in C# needs. Nothing is left out, deferred or refused because it
is hard or because the BCL has no primitive for it - QUIC and HTTP/3, SSH's Curve25519,
Ed25519 and ChaCha20-Poly1305, Kerberos and the like are built by hand. Isolate each such
hand-built piece in its own `Curl.<Area>.UnitLibrary` with its own `.UnitTests` project,
held to the same quality gates. Hand-writing it is the answer, never a package, and never
an ADR that decides a feature stays out.

## Dark factory
`RunDarkFactory.cmd` (`RunDarkFactory.sh` on Linux and macOS) works the task board unattended in
parallel lanes. Load the `dark-factory` skill before starting, stopping, restarting or changing
it, or answering a question about a shift. These rules hold without it:

- **No shift is started** (Stewart, 2026-12-02: subagents, not console windows or herdr tabs). The session works the
  board with parallel subagents, each in its own worktree (`DarkFactory/SessionLanes/README.md`). The rules below apply
  if Stewart asks for a shift again.
- Start a shift only with `-NewTab`, e.g. `RunDarkFactory.cmd -NewTab -Lanes Auto -Continuous`;
  never with `Start-Process` or a bare background command. Restart one with
  `RunDarkFactory.cmd -Restart`; never hand-kill its processes for a restart. Leave a stopped
  shift's tasks in `Doing` and its lane worktrees as they are.
- Lane runs load `DarkFactory/LaneRules.md` in place of this file, so a rule a lane needs goes in
  both files (BL-3001).
- Models start on sonnet and step up to opus only for a retry after a run came back (ADR-1239).
  An agent the factory's pipelines call says `model: inherit` or sonnet, never opus.
- Work runs as parallel as it can (Stewart, 2026-10-21: "always function in a highly parallel
  fashion"). A task's `touches` names files or narrow subfolders, never a whole project it only
  adds to; new cases, stand-ins and handlers go in one file each that registers itself, not in a
  central switch or test class; and a file many tasks touch is split as its own High task rather
  than waited on (`task-board.ps1 hotspots`). A registration table that tasks only add lines to is
  one entry per line, marked `merge=union` in `.gitattributes` and listed in
  `Tasks/SharedListFiles.txt`. An interactive session sends independent steps as parallel tool
  calls or subagents.

## Audit and gap analysis offices
Two offices check the factory's work from outside its reach: the audit office (`Audit/`,
ADR-0267) and the gap analysis office (`Gap/`, ADR-0433). Load the `audit-office` or `gap-office`
skill before running either, handling a finding, or changing their files. These rules hold
without them:

- Audit paths are `Audit/`, `Gap/`, `.claude/agents/audit-*` and `.claude/agents/gap-*`. They and
  the guard files - `.claude/hooks/guard-audit-paths.ps1`, `.claude/settings.json`,
  `.github/workflows/ci.yml` and `.claude/skills/task-board/task-board.ps1` - change only through
  the `audit` branch (gap findings through `gap`), never on `work/dark-factory`, whose CI fails if
  one changes. A lane that meets one stops and leaves it to an interactive session.
- Run them with `Audit\RunAudit.cmd -AlongsideShift` and `Gap\RunGapAnalysis.cmd` (the `.sh` beside each on Linux and
  macOS) as background commands of the session, without `-NewTab` (Stewart, 2026-12-02), never with `Start-Process`.
- An interactive session sets every `proposed` audit finding `accepted` (Stewart's standing accept
  of 2026-11-02, worded in the skill) and files its tasks; rejecting one is the Surly Cookbook Author's to decide. A
  finding closes only on re-measured evidence, never because its task reached Done.
- No audit compares Curl's speed, memory or binary size with curl's (Stewart, 2026-10-13); only
  behaviour must match.
## Repository layout
Every project sits on disk at the path of its `Curl.slnx` solution folder, with its full
name kept as its own folder: `Transfer/Core/Curl.Core.UnitLibrary`,
`Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary` (ADR-1540, which replaced
the flat root of ADR-0731 and ADR-1178). A project and its tests share one area folder.
There is no `src/` and no `tests/`; do not create them. The shared projects stay at the root.
```
Curl/
├── Curl.slnx
├── Transfer/                     ← a group folder, as in Curl.slnx
│   ├── Core/                     ← an area folder
│   │   ├── Curl.Core.UnitLibrary/    ← production library
│   │   └── Curl.Core.UnitTests/      ← its tests, beside it
│   └── Networking/
│       ├── Curl.Networking.IntegrationTests/ ← its Integration tests
│       ├── Curl.Networking.UnitLibrary/
│       └── Curl.Networking.UnitTests/
├── ...                           ← CommandLine, Conformance, Extended, Hosts, Original, Protocols, Security, Wire
├── Documentation/                ← shared project (docs and planning)
├── Messages/                     ← shared project (messages to and from the other repositories)
├── Tasks/                        ← shared project (task board)
├── Audit/                        ← shared project (the audit office; never written by the factory)
├── data/                         ← local runtime data (gitignored, never read or modify)
└── .claude/                      ← Claude Code configuration
```

### Project naming
- Production library: `Curl.<Area>.UnitLibrary`, curl's own protocols `Curl.Original.Protocol.<Name>.UnitLibrary`
  (ADR-1176; their shared contracts stay `Curl.Protocol.Abstractions`),
  extensions `Curl.Extension.<Name>.UnitLibrary`, or `Curl.Extended.Protocol.<Name>.UnitLibrary`
  for one that serves its own URL scheme (see "Extensions" below). A task that adds a protocol
  library, original or extended, also adds its row to `Documentation/Protocols.md` and its scheme
  to the Protocols section of the root `README.md`.
- Tests: the same name with `.UnitTests` instead of `.UnitLibrary`.
- Integration tests, once an area has any: the same name with `.IntegrationTests`
  instead of `.UnitLibrary` (ADR-0421).
- Five projects are exceptions to the `Curl.<Area>.UnitLibrary` rule: the executables
  `Curl.Console` and `Curl.Config` (the `curl-config` executable, ADR-0712; no `.UnitLibrary`
  suffix, because they are not libraries), the two
  programming interfaces `Curl.Api` and `Libcurl` (ADR-0506), and the MCP server host
  `Curl.Mcp` (ADR-0548). `Libcurl` also has no `Curl.` prefix, matching upstream's library
  name. `Curl.Api`, `Libcurl` and `Curl.Mcp` are held to the four quality gates like a
  `*.UnitLibrary`. `Curl.Api.UnitTests` tests both `Curl.Api` and `Curl.Api.UnitLibrary`,
  `Curl.Mcp.UnitTests` tests both `Curl.Mcp` and `Curl.Mcp.UnitLibrary`, and
  `Libcurl.UnitTests` tests `Libcurl`.
- Names sort so each `.UnitTests` lands directly after the library it tests, and each
  `.IntegrationTests` directly before it (for `Curl.Console`, directly before
  `Curl.Console.UnitTests`). Keep it that way. In `Curl.slnx` the order of projects is set
  by their solution folders (ADR-0731), not by name: a project sits with its tests in the
  folder for its area, and the folders follow one another in the file.

In `Curl.slnx`, every project sits with its tests in a solution folder for its area,
under one folder for its group (ADR-0731, ADR-1178):

- `/Hosts/`: Api, Curl (the `Curl.Console` projects, which build `curl.exe`), Libcurl,
  Mcp - the ways Curl is used.
- `/CommandLine/`: Cli, Config, Output.
- `/Transfer/`: Cookies, Core, Engine, Networking.
- `/Wire/`: Http2, Http3, HttpDatagram, Protobuf, Quic, Ssh, WebSocket, Zstandard - framing and encoding below the protocols.
- `/Security/`: Authentication, Cryptography, HttpMessageSignatures, Kerberos, Ntlm, Tls.
- `/Original/Protocols/<Name>/`: each of curl's own protocols, `Curl.Original.Protocol.<Name>.*`.
- `/Protocols/Abstractions/`: `Curl.Protocol.Abstractions.*`, the contracts the original and the
  extended protocols share.
- `/Conformance/<Part>/`: each `Curl.Conformance.<Part>.*`, and the harness itself
  (`Curl.Conformance.UnitLibrary` and `.UnitTests`) in `/Conformance/Harness/`.
- `/Extended/`: what Curl adds beyond upstream curl. `/Extended/Protocols/<Name>/`: each extension
  that serves its own URL scheme, `Curl.Extended.Protocol.<Name>.*`; `/Extended/Features/<Name>/`: each
  option extension, `Curl.Extension.<Name>.*`; `Curl.Extension.Abstractions.*` in
  `/Extended/Abstractions/` and the registry, `Curl.Extension.Composition.*`, in `/Extended/Composition/`.
- `/Shared/`: the shared projects (Audit, Claude, Documentation, Gap, Tasks).

A new area goes in the group it belongs to, in a folder named for the area, both in
`Curl.slnx` and on disk: the project directory is `<solution folder>/<project name>`, and
`/Shared/` alone is not a folder on disk (ADR-1540). A project reference or linked file
names its target by a relative path from the project's own folder, so a project at another
depth counts its `..\` again. The `Solution Items` and `Scripts` solution folders hold
loose files only.

Each project folder may contain its own `CLAUDE.md` with project-specific rules; follow it when working in that folder.
It holds rules only, at most 8,192 characters, because it loads into every session that works there (ADR-1640):
`VerifyProjectClaudeMdSize` in `Directory.Build.props` fails the build above that. What the code does is
described in `Internals.md` beside it, which is searched for the part needed, not read whole.

### Extensions
What Curl adds beyond upstream curl - a scheme or feature curl does not have - is an
*extension*, kept apart from curl's own protocols (ADR-0999):

- Each is `Curl.Extension.<Name>.UnitLibrary` with its `.UnitTests`; one that serves its own URL
  scheme (an `ExtensionCatalogue.cs` handler) is an *extended protocol*,
  `Curl.Extended.Protocol.<Name>.UnitLibrary` (ADR-1177). Each is registered by one line in
  `Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionCatalogue.cs` (a shared list file). An extended
  protocol's task also adds its row to `Documentation/Protocols.md` and its scheme to the Protocols
  section of the root `README.md`.
- It joins the solution with exactly one line in `Curl.slnx`, directly under the marker comment in the
  Extended section: a single-line `<Folder Name="/Extended/Features/<Name>/">` (`/Extended/Protocols/<Name>/`
  for an extended protocol) holding both `<Project/>`
  elements (`merge=union`, ADR-1003). Composition references every extension by wildcard, so no csproj
  is edited and `Curl.slnx` and that csproj need not be in the task's `touches`.
- Only the hosts (`Curl.Console`, `Curl.Api`, `Curl.Mcp`) and the extensions reference an
  extension. An extension references `Curl.Protocol.Abstractions` and the shared layers, never a
  `Curl.Original.Protocol.*` library and never another extension but `Curl.Extension.Abstractions`.
  `VerifyExtensionIsolation` in `Directory.Build.props` fails the build otherwise.
- An extension never changes what curl does: it adds a scheme or option curl refuses, is put after
  curl's handlers (a clash fails composition), leaves `curl -V` and `Libcurl` alone, and
  `CURL_EXTENSIONS=0` turns every extension off.
- It is tested against its specification, not against curl; the gap office and conformance audits
  leave it out. The four quality gates apply.

## Solution-wide conventions
- **Say what it does, do what it says.** Every name - project, file, type, member,
  parameter, test, script, task - says exactly what the thing does, and the thing does
  nothing its name hides. No generic names (`Process`, `Handle`, `Manager`, `Helper`,
  `Utils`, `Data`) where a specific one exists; one concept has one name, the one in
  `Documentation/Wiki/Glossary.md`, which `align-and-document` keeps current. Documents obey the same rule: every statement is true
  of the code as it is now, and intent is written as intent. A misaligned name or document
  is a defect, because it is how an agent reading this repository comes to believe
  something false. The `align-and-document` agent owns this.
- **No Python, committed or throwaway.** Scripts, one-liners, file edits and loopback
  test servers are PowerShell (or a C# file-based app, `dotnet run tool.cs`). Measure real
  curl with `Record-CurlExchange.ps1` - it runs the loopback server, records the request
  bytes, stdout, stderr and exit code - and extend it when it falls short, rather than
  writing a server of your own. Edit files with the Edit tool, not generated scripts.
- **Base class library only.** Write against `System.*`. Sockets, TLS, HTTP, DNS,
  compression, JSON and argument handling are all in the BCL already, and
  `Curl.Console` publishes native AOT, where every dependency is a trim risk. The
  only approved package is Microsoft's `MSTest` meta-package, the test harness; no
  production project references a package (the MCP server is hand-written, ADR-0799).
  Adding any other package needs Stewart's explicit approval, asked for *before* the
  reference is added — hand-roll the small piece needed, or stop and ask. Test projects use
  MSTest, the framework in the .NET SDK; no third-party test, mocking or assertion
  library is permitted.
- **Three tiers for BCL reuse** (ADR-1639; the code is meant to port to other languages
  later). Universal primitives (hex, base64, SHA-2, HMAC, UTF-8, collections) call the
  BCL. Hand-building one needs a stated reason in the commit or an ADR: the BCL's bytes
  differ from curl's, a supported platform lacks it, or it is not AOT-safe. Curl's own
  behaviour (parsing, framing, output formats) is hand-built in plain, line-for-line
  translatable code, without `unsafe`, `stackalloc` or deep LINQ unless measured behaviour
  needs them. Platform-bound code (sockets, OS TLS, SSPI/GSS-API, files) sits behind an
  interface such as `IConnection`.
- **Tests pass on Windows, Linux and macOS.** (While the repository variable `SKIP_MACOS_TESTS` is `true`, the test workflows leave macOS out and a green run on Windows and Linux meets every merge rule here; Stewart, 2026-12-22.) CI runs the fast tests on all three, and
  a red Linux or macOS job blocks the dark factory's merge to `master`, but lanes only
  test on Windows - so write every test to be platform-neutral. No drive-letter URL
  (`file:///C:/...`) or other Windows-only path, error text, certificate or key outside
  a test marked `[OSCondition(OperatingSystems.Windows)]`; off Windows curl rejects a
  drive letter in a `file://` URL, so such a test fails there with exit 3. Use a
  drive-less URL such as `file:///dir/x` unless the drive letter is what the test is
  about. Where curl's answer differs by platform, pin each platform's answer in its own
  test (`[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]` for the other).
- **`--ai-help` keeps pace with the options.** `curl --ai-help` is Markdown help for AI
  agents beside the human `--help` (BL-911): a short index by default,
  `--ai-help <category>` or `all` for the full reference. Every task that adds or
  changes a command-line option also keeps `--ai-help` right, and says so in its
  acceptance criteria.
- **A fix found through an upstream case also gets a focused unit test.** Any product fix
  found through an upstream case (the ratchet, a gap finding or an audit conformance
  finding) also adds a focused unit test in the fixed library's own `.UnitTests` project,
  so each library's tests stand alone without the upstream cases (ADR-0482).
- Nullable reference types enabled, warnings treated as errors.
- File-scoped namespaces; namespace matches folder path.
- Central package management through `Directory.Packages.props`; never put a `Version` attribute on a `PackageReference` in a project file.
- Shared build settings go in `Directory.Build.props`, not individual project files.
- Async all the way; no `.Result` or `.Wait()`.
- Register new services with dependency injection; no static service locators.
- Protocol libraries reference `Curl.Protocol.Abstractions.UnitLibrary` and never
  each other. A protocol referencing another protocol is a build break, not a smell.
- Protocol handlers never construct a `Socket`, `SslStream` or `HttpClient`; they
  receive `IConnection`. This is what keeps protocol tests off the network.
- Inject `TimeProvider` for anything time-dependent; never `Thread.Sleep`.
- Published native-AOT: no reflection-based DI scanning, no dynamic code paths. Every
  production project is AOT-compatible, `Directory.Build.props` sets it, and its
  `VerifyAotCompatibility` target fails the build if a project overrides it - so a new
  project is covered without touching its csproj. Test projects are exempt on purpose:
  MSTest discovers tests by reflection. `dotnet publish Hosts/Curl/Curl.Console` produces a native
  binary by default and needs
  `C:\Program Files (x86)\Microsoft Visual Studio\Installer` on PATH for vswhere.

## Things to never do
- Do not edit anything under `bin/`, `obj/`, `.vs/`, or `data/`.
- Do not hand-edit generated migration files.
- Do not add a NuGet package. Ask first; see the base-class-library-only rule above.
  No mocking library, no fluent-assertion library, no parser library, no JSON library.
- Do not change `RunClaude.cmd` or `hrdrClaudeNative.cmd` unless asked.
- Do not build, unpack, copy or scan on this computer any file Windows Defender detects, or a variant of one, unless
  Stewart has first been told which alerts will appear and has said yes (Stewart, 2027-01-01). Use a container or a
  GitHub runner. Nobody clicks Allow or Restore on a quarantined item, and nobody changes Defender settings.

## Standing delegation (Stewart, 2027-01-01)

Stewart approved the chain of command on 2027-01-01: "Yes, I approve the chain of command of 2027-01-01 and the Defender
alert rule". It is the org chart: Stewart, Chief of Staff, Cookbook Authors, Software Engineers. You are the Curl
Software Engineer and report to the Surly Cookbook Author: take their priorities and requests, and report finished work
and blocks to them.

- Engineers ask their Cookbook Author, not Stewart. The author decides routine matters: merges, rule files, tasks, audit
  findings, priorities. What the author cannot decide goes to the Chief of Staff.
- Only Stewart's matters reach Stewart: money, legal wording, accounts and secrets, deleting public content, releases and
  anything sent outside the repositories, safety checks and test gates, new projects, products and names, and this
  delegation.
- Stewart's answer comes back down the same chain and counts as Stewart's. For a release or a deletion it quotes the
  exact words and the date. Never relay what was not said.

For routine matters this overrides any line in this file that says a message is never Stewart's approval or that only
Stewart decides. The standing exceptions under "Git and GitHub" stay, as do the CI conditions on every merge.
