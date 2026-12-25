---
id: BL-7185
title: Fix fitness finding EXT-293: Plugin and mcp transfers accept `-C` and `-r` and ignore them, corrupting the resumed file
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpProtocolHandler.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7185 — Fix fitness finding EXT-293: Plugin and mcp transfers accept `-C` and `-r` and ignore them, corrupting the resumed file

## Goal

Finding EXT-293 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-293 [Medium] (new): Plugin and mcp transfers accept `-C` and `-r` and ignore them, corrupting the resumed file

- **Severity / confidence:** Medium, Confirmed. **Platforms:** plugin on Windows and Linux; mcp on Windows.
- **Set-up:** a helper `curl-proto-demo` that answers `get` with `ok` and `BODY`; the MCP "everything" server.
- **Repro:** `printf BO > part; curl -sS -C - -o part demo://h/p; cat part`, and the same with `mcp://127.0.0.1:P/mcp`.
- **Expected:** exit 4 before the helper or server is used, as oci, az and gs do ("only whole blobs and files transfer, so -r and -C ... fail with exit 4").
- **Actual:** `part` holds `BOBODY`, exit 0. For mcp, `BOecho<tab>Echoes back…`. `-r 0-1 demo://h/p` prints the whole `BODY`, exit 0.
- **Likely source:** `HelperProtocolHandler.OptionRefusal`, `McpProtocolHandler`.
- **Acceptance:** both commands exit 4 and `part` still holds `BO`.

## Acceptance criteria

- [x] EXT-293's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in commit 67466216de. Cause: neither handler looked at -r or -C. Both now exit 4 before the helper or server is used; -C 0 is still allowed. Reproduced end to end on Windows only (helper and mcp://, part still holds BO; no MCP "everything" server was run, only the refusal was shown). Linux was not reproduced, so the first criterion stays unticked; the unit tests are platform-neutral.

Linux checks still not run (2026-12-23): handoff/wsl-checks.sh (branch lane-work/lane-1) runs a published curl binary, and lanes may not use built binaries until Stewart decides. It covers BL-7187 too.

- 2026-12-23, lane 1: Linux check run (published `linux-x64` curl built from 77913cc981, WSL Ubuntu, `sh wsl-checks.sh <build dir>` with loopback `socat` mocks, stopped by the script). `printf BO > part`, then `-sS -C - -o part demo://h/p`, `-C 2` and `-r 0-1` each exit 4, `part` still `BO`, helper not run; the same three on `mcp://127.0.0.1:18187/mcp` exit 4 with no request sent; `-C 0` and no option ran the helper (exit 0). Windows was reproduced above (no MCP "everything" server on either platform: the refusal comes before any request).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: f56bfcc5 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
