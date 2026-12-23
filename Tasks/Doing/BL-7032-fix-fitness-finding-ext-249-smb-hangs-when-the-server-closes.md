---
id: BL-7032
title: Fix fitness finding EXT-249: smb hangs when the server closes the connection
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbMessageReader.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbSessionEstablisher.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7032 — Fix fitness finding EXT-249: smb hangs when the server closes the connection

## Goal

Finding EXT-249 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-249: smb hangs when the server closes the connection

- **Severity / confidence:** Medium, Confirmed.
- **Area / platform:** smb, smbs. Windows and Linux.
- **Set-up:** a TCP listener on P that accepts, reads the first request and closes the connection.
- **Repro:** `curl -sS -u a:b smb://127.0.0.1:P/s/f`
- **Expected:** a prompt receive error such as exit 56, as redis and nats give.
- **Actual:** no output and no exit. The process was still running when killed: after 20 s (Windows, 2x) and after 7 s (Windows and Linux). With `-m` it ends only at the limit, with exit 28. Cutting a real Samba session at 38 different byte positions gave exit 28 every time (Windows).
- **Likely source:** `SmbMessageReader` and `SmbSessionEstablisher`; a zero-byte read is not treated as end of stream.
- **Acceptance check:** the repro exits non-zero within 2 seconds without `-m`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] EXT-249's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 9a9a2f7c be179a8f 06ae493a c271975f efc6e1b7.
