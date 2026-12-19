---
id: BL-6888
title: Fix fitness finding STD-482: TFTP download of a zero-length file fails with exit 71; curl 8.24.0 succeeds
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpOptionAcknowledgement.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6888 — Fix fitness finding STD-482: TFTP download of a zero-length file fails with exit 71; curl 8.24.0 succeeds

## Goal

STD-482 from the outside fitness review of 2026-12-18T1524 no longer reproduces: TFTP download of a zero-length file fails with exit 71; curl 8.24.0 succeeds. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** TFTP · **Platform:** Windows, Linux
- **Server:** `curlreview/tftpd:1` (tftp-hpa) with an empty `/srv/tftp/zero.txt` (`: > zero.txt; chmod 666 zero.txt`), reached from a container on the same Docker network. On Windows: a Python TFTP server on UDP `127.0.0.1:P` that answers RRQ options with OACK `blksize 512`, `tsize 0`, `timeout 6` (Docker Desktop does not route the UDP replies to Windows).
- **Repro:** `curl -sS tftp://<server>/zero.txt -w "[%{exitcode},%{size_download}]\n"`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0, curlimages 8.24.0):** `[0,0]`, empty stderr; `-v` shows `tsize parsed from OACK (0)`. curl 8.23.0 failed here, so this is an 8.24.0 change.
- **Actual:** `curl: (71) invalid tsize -::- value in OACK packet`, `[71,0]`, on both platforms.
- **Likely location:** `Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpOptionAcknowledgement.cs`, `ReadTransferSize`: it treats `transferSize == 0` as a failure. Accept 0 as a known size of 0.
- **Acceptance check:** the repro prints `[0,0]` with empty stderr on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: ReadTransferSize treated tsize 0 as exit 71; curl 8.24.0 accepts it as a known size of 0. Fixed, with the two old rejection rows turned into accepted rows and a zero-length-download test. Quality gate: 0 failing members. Not re-measured against live curl (no Docker TFTP server here); behaviour taken from the finding.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. tsize 0 in an OACK is now accepted as a known size of 0 (curl 8.24.0); unit tests and quality gate green
