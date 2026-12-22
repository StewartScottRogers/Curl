---
id: BL-6990
title: Fix fitness finding EXT-236: smb `-a -T` replaces the remote file instead of appending, with exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6990 — Fix fitness finding EXT-236: smb `-a -T` replaces the remote file instead of appending, with exit 0

## Goal

Finding EXT-236 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-236: smb `-a -T` replaces the remote file instead of appending, with exit 0

- **Severity / confidence:** High (overwrites remote data; realistic for log uploads), Confirmed.
- **Area / platform:** smb, smbs. Windows and Linux.
- **Set-up:** Samba with `server min protocol = NT1`, share `s`, user `alice:apw`, remote file `log.txt` holding `ORIGINAL-LOG`.
- **Repro:** `curl -sS -a -u alice:apw -T new.txt smb://127.0.0.1:P/s/log.txt`
- **Expected:** the data is appended, or the option is refused before anything is written. The port already refuses unsupported options with exit 4 for the `oci`, `az` and `abfs` schemes.
- **Actual:** exit 0, no message, and `log.txt` holds only the new text. `-C 1 -T` is ignored in the same way: the whole file is rewritten.
- **Likely source:** `SmbProtocolHandler.cs`.
- **Acceptance check:** the file is `ORIGINAL-LOG` followed by the new text, or the command fails and the file is unchanged.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] EXT-236's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: bb9d8a4b be179a8f 06ae493a c271975f efc6e1b7.
