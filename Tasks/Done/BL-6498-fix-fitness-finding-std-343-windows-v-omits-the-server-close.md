---
id: BL-6498
title: Fix fitness finding STD-343: Windows `-v` omits the server close_notify lines on TLS 1.2 and on the `--cacert` revocation path
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6498 — Fix fitness finding STD-343: Windows `-v` omits the server close_notify lines on TLS 1.2 and on the `--cacert` revocation path

## Goal

STD-343 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `-v` omits the server close_notify lines on TLS 1.2 and on the `--cacert` revocation path. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-343`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** `-v` diagnostics, Windows build
- **Repro:** `curl-port -sv -o NUL --cacert root.pem https://localhost:<p>/` against `openssl s_server -www -tls1_2` (which sends close_notify after the page); also with `-k`.
- **Expected (System32 curl 8.23.0):** `* schannel: server close notification received (close_notify)`, then `* schannel: server indicated shutdown in a prior call` and `{ [0 bytes data]`.
- **Actual:** the lines are absent (with `-k`, the first and third are absent). A TLS 1.3 server with `--ssl-no-revoke` matches.
- **Acceptance check:** the `-v` output of both forms contains the same three lines as curl's.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the `-v` output of both forms contains the same three lines as curl's.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl's Schannel build writes `schannel: server close notification received (close_notify)` when it takes in the server's alert, then, at the read that returns 0, `schannel: server indicated shutdown in a prior call` and `{ [0 bytes data]`. Curl wrote them only where `SessionTicketRecordDetector` could tell a TLS 1.3 `close_notify` from the sizes of the records of the first read that returned plaintext. So (1) a TLS 1.2 `SslStream` connection, whose detector `FollowTicketRecordsAfterHandshake` dropped, never reported them (the `-k` and `--ssl-no-revoke` forms), (2) the hand-built client, which `--cacert` with revocation checking routes to, had no close-notify reporting at all, and (3) a TLS 1.3 `SslStream` response that took more than one read (seen with `-k`) missed them too.

Fix: `SessionTicketRecordDetector` can watch alert records only (`WatchAlertRecordsOnly`) for TLS 1.2, where an alert keeps its record type 21 in the clear; `ReportCloseNotifyAlert` reports a whole alert record after the handshake as the received `close_notify`, in the read that took it in, before its data. `FollowTicketRecordsAfterHandshake` keeps the detector for TLS 1.2. `SslStreamConnection.ReportShutdownAfterCloseNotify` now reports the close notification first, once (`ReportCloseNotifyOnce`), when the 0 read comes with it not yet seen, so a TLS 1.3 read that the size heuristic missed still prints the three lines. `HandBuiltTlsConnection` reports the three lines at the read that returns 0 at the server's `close_notify`. The OpenSSL build reports none of them.

Measured with System32 curl 8.23.0 (Schannel) against `openssl s_server -www` on loopback, TLS 1.2 and TLS 1.3, with `-k`, `--cacert root.pem --ssl-no-revoke` and `--cacert root.pem --ssl-revoke-best-effort` (the hand-built route; plain `--cacert` exits 60 in both curls, the root having no revocation information). Before: Curl printed none of the three lines for TLS 1.2 `-k` and `--ssl-no-revoke`, the `--cacert` revocation route printed none, and TLS 1.3 `-k` printed none. After: TLS 1.2 `-k` prints close notification (before `HTTP 1.0, assume close after body`), `{ [4441 bytes data]`, prior call, `{ [0 bytes data]`, exactly as curl; TLS 1.3 `-k` and the hand-built `--cacert --ssl-revoke-best-effort` route now print all three lines, with the close notification after the data instead of before it; TLS 1.3 `--cacert --ssl-no-revoke` already matched. Curl 8.23.0 itself varies on TLS 1.2: in some runs (alert read separately from the data) it omits the `prior call` line, so only the close notification and `{ [0 bytes data]` are constant; Curl always prints all three.

Tests: `FitnessStd343Tests` (the detector's TLS 1.2 alert watch, the 0-read reporting, the hand-built TLS 1.2 connection against an in-memory server, and the OpenSSL build printing nothing); two existing tests changed to the new behaviour (`Cgr225RemainderTests` no longer expects silence at a 0 read whose alert was not seen; `FollowTicketRecordsAfterHandshake` TLS 1.2 now keeps the detector, the dropped case is a version that is neither TLS 1.2 nor 1.3).

Not verified: the order of the close notification line relative to the data on the hand-built route and on a TLS 1.3 response that took several reads (Curl prints it with the final read, curl with the read that holds the alert); a server that sends its `close_notify` well after the data; TLS 1.3 `-k` against a server whose response is a single read (already matched).
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: b097eed3 541ea863 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Windows -v now prints the close_notify, prior-call and 0-bytes lines on TLS 1.2 and the hand-built route, as System32 curl 8.23.0
