---
id: BL-7034
title: Fix fitness finding EXT-251: smb file names outside ASCII cannot be read, and uploads create garbled names
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitTests]
requirement: none
created: 2026-12-21
completed:
---
# BL-7034 — Fix fitness finding EXT-251: smb file names outside ASCII cannot be read, and uploads create garbled names

## Goal

Finding EXT-251 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-251: smb file names outside ASCII cannot be read, and uploads create garbled names

- **Severity / confidence:** Medium, Confirmed.
- **Area / platform:** smb, smbs. Windows and Linux.
- **Set-up:** Samba with NT1 allowed, share `s`, holding `höhe ü.txt`.
- **Repro:**
  - `curl -sS -u alice:apw "smb://127.0.0.1:P/s/h%C3%B6he%20%C3%BC.txt"`
  - `curl -sS -u alice:apw -T a.txt "smb://127.0.0.1:P/s/%C3%B1ame.txt"`, then list the share on the server.
- **Expected:** the first returns the file. The second creates `ñame.txt`.
- **Actual:** the first gives `curl: (78) Remote file not found`. The second exits 0 but creates a file with a garbled name.
- **Likely source:** the smb message encoder sends raw UTF-8 bytes without the SMB1 Unicode flag.
- **Acceptance check:** both commands exit 0, and the server lists `ñame.txt`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] EXT-251's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: tree connect and open sent the URL's UTF-8 bytes without SMB_FLAGS2_UNICODE. A name outside ASCII now goes as UTF-16LE to a server offering CAP_UNICODE (ADR-1745).
- Not proven: criterion 1. No Samba is available on the lane's machine (Docker daemon off, no smbd in WSL), so the wire layout is pinned from MS-CIFS in SmbUnicodeNameTests but was not run against a server. Run the finding's two commands against Samba before closing EXT-251.
- The tests were written with the fix, not seen failing first.
- Commit: fix(smb): BL-7034.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 22e61103 be179a8f 06ae493a c271975f efc6e1b7.
