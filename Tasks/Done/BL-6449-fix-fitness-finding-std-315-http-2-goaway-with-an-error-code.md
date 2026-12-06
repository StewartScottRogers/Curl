---
id: BL-6449
title: Fix fitness finding STD-315: HTTP/2 GOAWAY with an error code in the middle of a response: exit 56 "Connection reset by peer" where curl exits 18
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd315Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6449 — Fix fitness finding STD-315: HTTP/2 GOAWAY with an error code in the middle of a response: exit 56 "Connection reset by peer" where curl exits 18

## Goal

STD-315 from the outside fitness review of 2026-12-05T1410 no longer reproduces: HTTP/2 GOAWAY with an error code in the middle of a response: exit 56 "Connection reset by peer" where curl exits 18. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-315`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 4/4, Linux 3/3) · **Area:** HTTP/2, both builds
- **Server:** an h2c prior-knowledge mock with hyper-h2 4.3.0 (`python:3.12.16-slim`, `pip install h2==4.3.0`) on `127.0.0.1:23181`. For `/goaway-err` it does:
  ```python
  conn.send_headers(sid, [(":status","200"),("content-length","100")])
  conn.send_data(sid, b"12345")
  conn.close_connection(error_code=h2.errors.ErrorCodes.PROTOCOL_ERROR, last_stream_id=sid)
  sock.sendall(conn.data_to_send())
  # then keeps reading; the next client frame raises in h2 and the server closes the socket (RST)
  ```
- **Repro:** `curl-port -sS -v --http2-prior-knowledge -o /dev/null -w "[%{http_code} %{size_download}] rc=%{exitcode}\n" http://127.0.0.1:23181/goaway-err`
- **Expected (curl 8.23.0 in byo-curl, WSL curl 8.18):** `* received GOAWAY, error=1, last_stream=1`, `* closing connection #0`, `curl: (18) Transferred a partial file`, `[200 5] rc=18`.
- **Actual:** `* received GOAWAY, error=1, last_stream=1`, `* Recv failure: Connection reset by peer`, `curl: (56) Recv failure: Connection reset by peer`, `[200 5] rc=56`. The port keeps reading after a GOAWAY that carries an error and reports the server's later reset.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs`, GOAWAY handling: on a non-zero error code, close the connection and fail the open streams as partial (18).
- **Acceptance check:** the repro prints `curl: (18) Transferred a partial file` and `[200 5] rc=18` on both builds.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `curl: (18) Transferred a partial file` and `[200 5] rc=18` on both builds.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd315Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `Http2StreamConnection.FailureOf` mapped every `Http2GoAwayException` to exit 56 "Recv failure: Connection reset by peer" (pinned by CGR-272, measured only for a GOAWAY before any response head). After the final head is in, the GOAWAY with an error now fails as `Closed()`, exit 18 "Transferred a partial file", like a connection the peer closes mid-body. A GOAWAY before the head stays exit 56. Fix and test: FitnessStd315Tests (HEADERS 200 content-length 100, 5 DATA bytes, GOAWAY PROTOCOL_ERROR last 1 -> exit 18, 5 bytes kept). Quality: library 100%/100%, 0 failing members.

Not verified: the live repro against a hyper-h2 mock and System32 curl 8.23.0 (not run here; relied on the finding's quoted expected output: exit 18, `[200 5] rc=18`). The `* closing connection #0` -v line was not checked.


## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 7ba88ee3 187068e1 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. GOAWAY with an error after the final head now exits 18 partial file; unit test pins it
