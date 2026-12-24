---
id: BL-7186
title: Fix fitness finding EXT-294: `--checksum` stops `--retry` from retrying a 503
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Checksum/Curl.Extension.Checksum.UnitLibrary/ChecksumTransferHook.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7186 — Fix fitness finding EXT-294: `--checksum` stops `--retry` from retrying a 503

## Goal

Finding EXT-294 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-294 [Medium] (new): `--checksum` stops `--retry` from retrying a 503

- **Severity / confidence:** Medium, Confirmed twice with a control. **Platforms:** Windows.
- **Set-up:** the server answers 503 `busy` first, then 200 with the right file.
- **Repro:** `curl -sS --retry 2 --retry-delay 1 --checksum sha1:<correct> http://127.0.0.1:P/f -o fo -w '%{http_code} r=%{num_retries}\n'`
- **Expected:** `200 r=1`, exit 0, as without `--checksum` (control).
- **Actual:** `curl: (61) checksum mismatch…`, `503 r=0`, exit 61. The error page is hashed as the download, and exit 61 is not retried. Adding `-f` or `--retry-all-errors` makes it work.
- **Likely source:** `ChecksumTransferHook`.
- **Acceptance:** the command gives `200 r=1` and exit 0.

## Acceptance criteria

- [ ] EXT-294's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- Stopped for a reboot, 2026-12-23: fix, test, ADR-1833 and README row are written but UNBUILT and UNTESTED, saved on the lane-work branch, not on work/dark-factory. Next: build and test `Curl.Extension.Checksum.UnitTests`, Composition and Extended conformance, run Measure-CodeQuality and format on the Checksum library, reproduce on linux-x64 (`handoff/e2e.sh <curl> 7186`), tick, commit, push.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c2a7781d be179a8f 06ae493a c271975f efc6e1b7.
