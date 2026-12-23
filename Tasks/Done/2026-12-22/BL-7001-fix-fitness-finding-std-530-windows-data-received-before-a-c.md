---
id: BL-7001
title: Fix fitness finding STD-530: Windows: data received before a corrupted TLS record is lost
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectionStream.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsRecordBoundaryFinder.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7001 — Fix fitness finding STD-530: Windows: data received before a corrupted TLS record is lost

## Goal

Finding STD-530 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-530: Windows: data received before a corrupted TLS record is lost

- **Severity:** Medium. **Confidence:** Confirmed (3 of 3 without `-v`). **Area:** TLS reads. **Platform:** Windows.
- **Server:** a TLS mock that sends one record with `HTTP/1.1 200 OK`, `Content-Length: 20` and the body bytes `12345`, then a second record with its last byte flipped. Tested over TLS 1.2 and 1.3.
- **Repro:** `curl -sS --ssl-no-revoke -k https://localhost:P/ -w "[%{size_download}]"`
- **Expected (the official Windows curl 8.24.0, Windows' own curl 8.23.0, Git for Windows curl 8.22.0; the Linux port also writes the data):** `12345[5]`, exit 56.
- **Actual:** `[0]`, exit 56. With `-v` over TLS 1.3 the data did appear once, so timing plays a part.
- **Likely source:** the Windows `SslStream` read path; the failure of the second record replaces the bytes already decrypted.
- **Acceptance check:** the repro prints `12345[5]` and exits 56.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-530's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Reproduced on Windows with a loopback TLS 1.2 and 1.3 server: `[0]` when both records came in one segment, `12345[5]` when they came
  300 ms apart. Git for Windows curl 8.22.0 and Windows' curl 8.23.0 print `12345[5]`, exit 56, either way. Cause: `SslStream.ReadAsync` decrypts
  every whole record it holds and throws away the earlier ones' plaintext when a later one fails. Fixed in `98934e8393` (ADR-1719): `ConnectionStream` ends each
  read at a record's end and `SslStreamConnection` goes through the held records itself, keeping the failure for the next read. The repro now prints
  `12345[5]`, exit 56, in 8 of 8 runs. Tests: `FitnessStd530Tests.cs`, `TlsRecordBoundaryFinderTests.cs`. Left as it is: a bad record received
  in the same segment as the server's last handshake message. The official 8.24.0 build and Linux were not run here; the fix is platform-neutral.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 20629ef1 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51206707894 passed on Windows, Linux and quality; macOS had no runner yet
