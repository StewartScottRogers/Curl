# ADR-1540: Projects sit on disk under their solution-folder paths

- Status: Accepted
- Date: 2026-12-04
- Asked for and approved by Stewart, 2026-12-04 ("approve the move"). Supersedes the flat-disk
  sentences of ADR-0731 and ADR-1178; the rest of both stands.

## Context

ADR-0731 and ADR-1178 grouped the projects into solution folders in `Curl.slnx` (Hosts,
CommandLine, Transfer, Wire, Security, Original, Protocols, Conformance, Extended) and kept every
project directory flat at the repository root: "Solution folders change only `Curl.slnx`; no build,
test or script reads them. Folders on disk stay flat." With 242 projects the root became one long
run of folders that matched nothing a reader saw in the solution. Stewart asked for the disk to
follow the solution.

## Decision

- Each project directory moves to `<solution folder path>/<project name>`, keeping its full name:
  `Curl.Core.UnitLibrary` is now `Transfer/Core/Curl.Core.UnitLibrary`, and
  `Curl.Original.Protocol.Ftp.UnitLibrary` is `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary`.
  Project names, assembly names and namespaces do not change.
- The shared projects (`Audit`, `.claude`, `Documentation`, `Gap`, `Tasks`) and `DarkFactory`
  stay at the root: tools and skills find them there. `/Shared/` is a solution folder only.
- The move is one commit of `git mv` alone, so `git log --follow` and blame follow each file; the
  path fixes are separate commits.
- References stay relative from each project's folder (`..\..\..\Protocols\Abstractions\...`), as
  `dotnet add reference` writes them. The two wildcard references in
  `Curl.Extension.Composition.UnitLibrary` (ADR-1003) read `..\..\Features\*\Curl.Extension.*.UnitLibrary`
  and `..\..\Protocols\*\Curl.Extended.Protocol.*.UnitLibrary`; they resolve the same 42 extensions and
  21 extended protocols as before the move.
- Code that found projects by listing the root, or by taking a path's first folder as its project,
  now finds the folder that holds `<name>.csproj` at any depth (`DarkFactory/AffectedTests.ps1`,
  `Integrate.ps1`'s gated libraries, the audit tools), or reads `Curl.slnx`
  (`ProtocolIsolationTests`). The task board's overlap test compares `touches` both as written and
  from the project folder on, so a task naming `Curl.Core.UnitLibrary` still meets one naming
  `Transfer/Core/Curl.Core.UnitLibrary/A.cs`.

## Consequences

- A new project goes in its area folder on disk as well as in `Curl.slnx` (the `new-project` skill,
  CLAUDE.md, `DarkFactory/LaneRules.md`).
- Windows paths grow: the longest project directory is 94 characters
  (`Extended/Features/WebSocketExtendedConnect/Curl.Extension.WebSocketExtendedConnect.UnitLibrary`).
  Checkouts and worktrees keep short root paths.
- Archived tasks, earlier ADRs and audit and gap findings keep the old flat paths as history.
