---
id: BL-7187
title: Fix fitness finding EXT-295: `--openapi` sends the request to another resource when a path parameter is `..` or empty
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenApi/Curl.Extension.OpenApi.UnitLibrary/OpenApiParameterSerializer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7187 — Fix fitness finding EXT-295: `--openapi` sends the request to another resource when a path parameter is `..` or empty

## Goal

Finding EXT-295 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-295 [Medium] (new): `--openapi` sends the request to another resource when a path parameter is `..` or empty

- **Severity / confidence:** Medium (a DELETE can reach the wrong resource), Confirmed. **Platforms:** Windows (GET), Linux (DELETE).
- **Set-up:** a description with server `http://127.0.0.1:P/echo/v1` and `DELETE /pets/{id}`, operationId `deletePet`, `id` a required path parameter.
- **Repro:** `curl -sS --openapi s.json --operation deletePet id=..`, and the same with `id=` (as from an unset shell variable).
- **Expected:** exit 2. ADR-1083: "A missing required parameter (every path one) fails with exit 2", and values are percent-encoded so they stay one segment.
- **Actual:** `DELETE /echo/v1/` and `DELETE /echo/v1/pets/`, exit 0. `a/b` is encoded correctly; only dot segments and empty values escape.
- **Likely source:** the OpenApi path parameter serializer. curl then removes the dot segment.
- **Acceptance:** `id=..`, `id=.` and `id=` exit 2 and nothing is sent.

## Acceptance criteria

- [x] EXT-295's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in commit a91c92f987 (ADR-1083 updated). Cause: percent-encoding leaves dots and an empty value as they are, so the URL lost or merged a segment. Empty path values and segments that become empty, "." or ".." now exit 2 with no request. Reproduced end to end on Windows (GET and DELETE forms via a loopback server). Linux was not reproduced, so the first criterion stays unticked.

Linux checks still not run (2026-12-23): handoff/wsl-checks.sh runs a published curl binary, and lanes may not use built binaries until Stewart decides.

- 2026-12-23, lane 1: Linux check run (published `linux-x64` curl built from 77913cc981, WSL Ubuntu, `sh wsl-checks.sh <build dir>` with loopback `socat` mocks, stopped by the script), with the script's description file corrected (one brace too many after `deletePet`). `--openapi s.json --operation deletePet` and `getPet` with `id=..`, `id=.` and `id=` each exit 2 and nothing was sent; `id=7` sent `/echo/v1/pets/7`. Windows was reproduced above.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: f90e506e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
