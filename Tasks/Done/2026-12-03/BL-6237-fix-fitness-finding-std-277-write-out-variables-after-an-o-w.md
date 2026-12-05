---
id: BL-6237
title: Fix fitness finding STD-277: write-out variables after an -o write failure (exit 23) differ from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Curl.Console.UnitTests/OutputWriteFailureWriteOutTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6237 — Fix fitness finding STD-277: write-out variables after an -o write failure (exit 23) differ from curl

## Goal

STD-277 from the outside fitness review of 2026-12-02T1448 no longer reproduces: write-out variables after an -o write failure (exit 23) differ from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `-w`, Windows build.
- **Mock server (Python, `127.0.0.1:44000`):** `/redir?code=302&to=/echo` answers 302 with `Location: /echo` and body `moved\n`; `/status?code=200&body=` answers 200 with an empty body.
- **Repro** (the directory `nodir` does not exist):
  - (a) `curl -sS -o nodir/x -w "[%{redirect_url}|%{http_code}]" "http://127.0.0.1:44000/redir?code=302&to=/echo"`
  - (b) `curl -sS -o nodir/x -w "[%{http_code}|%{num_connects}|%{remote_port}|%{errormsg}]" "http://127.0.0.1:44000/status?code=200&body="`
- **Expected (REF1 8.22):** (a) `[|302]`, exit 23, stderr `curl: (23) client returned ERROR on write of 6 bytes`; (b) `[200|1|44000|Failed writing received data to disk/application]`, exit 23.
- **Actual (.NET Windows):** (a) `[http://127.0.0.1:44000/echo|302]` (also in `%{json}`, and with `--max-filesize 2` or `-D -`); (b) `[000|0|-1|]`, exit 23, although the request was sent and the 200 received (the server log shows it).
- **Likely location:** `Curl.Console` write-out reporting when a transfer fails on a body write (`CurlCommandRunner.OutputFileTransfer.cs`, `ReportAsync`).
- **Acceptance check:** (a) prints `[|302]`; (b) prints `[200|1|44000|Failed writing received data to disk/application]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] (a) prints `[|302]`; (b) prints `[200|1|44000|Failed writing received data to disk/application]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/OutputWriteFailureWriteOutTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Re-measured with curl 8.23.0 on loopback, -o nodir/x: (a) `[|302]` exit 23; (b) `[200|1|<port>|Failed writing received data to disk/application]` exit 23, no stderr. Before: Curl printed the redirect URL and `[000|0|-1|]`. Fix in DeferredOutputFileStream.CompleteAsync: a failed first write drops the report redirect URL; a bodiless success whose empty file cannot be created keeps its report and sets WriteOutErrorMessage. After the fix the built curl.exe prints the reference output byte for byte. Curl.Console.UnitTests fast tests: 3596 passed, 41 skipped, 0 failed (incl. 2 new). Measure-CodeQuality.ps1 -Library Curl.Console: 0 failing, 100% line and branch, worst CRAP 10. dotnet build -warnaserror clean. Only Curl.Console changed.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 8f3c02b5 510470c2 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. STD-277 fixed and measured against curl 8.23.0
