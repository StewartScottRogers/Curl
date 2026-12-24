---
id: BL-7198
title: Fix fitness finding EXT-300: `--connect-rpc stream` hides an HTTP error answer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ConnectRpc]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7198 — Fix fitness finding EXT-300: `--connect-rpc stream` hides an HTTP error answer

## Goal

Finding EXT-300 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-300 [Low] (new): `--connect-rpc stream` hides an HTTP error answer

- **Severity / confidence:** Low, Confirmed once on Windows.
- **Repro:** the server answers 404 with `Content-Type: application/json` and `{"code":"not_found"}`. `curl -sS --connect-rpc stream -d '{}' http://127.0.0.1:P/x`
- **Expected:** the error is shown, as `--connect-rpc unary` and `--grpc-web` do for replies that are not theirs.
- **Actual:** `curl: (8) Connect: the response ends inside an enveloped message`, no body, no status.
- **Likely source:** the ConnectRpc streaming response reader does not check status or content type.
- **Acceptance:** output or message names 404 or `not_found`.

## Acceptance criteria

- [x] EXT-300's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by the commit `fix(connectrpc): BL-7198` (ADR-1863). Cause: `ConnectTransferHook` read every answer as enveloped
messages, whatever its status. An answer whose status is not 200 is now written unchanged, as a unary call's is.

Measured on 2026-12-24 on Windows with the built curl and the finding's 404: before, exit 8 and no output; after,
`{"code":"not_found"}` and exit 0, exit 22 with `-f`, and `%{http_code}` 404.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 85f9cceb be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
