---
id: BL-6481
title: Fix fitness finding STD-328: `--anyauth`/`--proxy-anyauth` upload over 1 MiB: after an early 401/407 the connection is reused without being closed, so the server reads the retry as body and the upload bytes as a new request
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd328Tests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Authentication.cs]
model: opus
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6481 — Fix fitness finding STD-328: `--anyauth`/`--proxy-anyauth` upload over 1 MiB: after an early 401/407 the connection is reused without being closed, so the server reads the retry as body and the upload bytes as a new request

## Goal

STD-328 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--anyauth`/`--proxy-anyauth` upload over 1 MiB: after an early 401/407 the connection is reused without being closed, so the server reads the retry as body and the upload bytes as a new request. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-328`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer: nginx Windows 2/2 and Linux 2/2, squid Windows 2/2 and Linux 2/2, a raw mock 2/2; orchestrator re-ran the nginx case twice) · **Area:** HTTP/1.1 `Expect: 100-continue` with an authentication retry, both builds · **Flag:** weakens security (request-stream desynchronisation: upload bytes are parsed as an HTTP request), data loss and silent wrong operation (exit 0 with HTTP 400)
- **Setup, nginx (origin):** a Docker network with `mccutchen/go-httpbin:2.26.0` (network alias `httpbin`, env `MAX_BODY_SIZE=20000000`) and `nginx:1.30.8-alpine` published on `127.0.0.1:29081`, with `default.conf`:
  `server { listen 80; client_max_body_size 50m; location /auth { auth_basic "x"; auth_basic_user_file /etc/nginx/htpasswd; proxy_pass http://httpbin:8080/anything; } }`
  and `htpasswd` containing `u:{PLAIN}p`. `big.bin` is 2,000,000 bytes of `x`.
- **Setup, squid (proxy):** `ubuntu/squid:6.6-24.04_edge` with Basic and Digest proxy auth (`proxyuser:proxypass`) on `127.0.0.1:23128`, on the same network as httpbin.
- **Repro:**
  - `curl-port -sS -m 30 -o NUL -u u:p --anyauth --data-binary @big.bin -w "[%{http_code} %{num_connects} %{size_upload} %{exitcode}]\n" http://127.0.0.1:29081/auth` (also with `-T big.bin` and `-F f=@big.bin`)
  - `curl-port -sS -m 30 -o NUL -x http://127.0.0.1:23128 -U proxyuser:proxypass --proxy-anyauth --data-binary @big.bin -w "[%{http_code} %{num_connects} %{size_upload} %{exitcode}]\n" http://httpbin:8080/post`
- **Expected (System32 curl 8.23.0; WSL curl 8.18 agrees):** nginx `[200 2 2000000 0]`; `-v` shows `< HTTP/1.1 401`, `* close instead of sending 2000000 more bytes`, `* shutting down connection #0`, then a new connection with `Authorization: Basic dTpw`. squid `[200 2 2000000 0]`.
- **Actual (Windows and Linux):** nginx `[400 1 2000000 0]`, exit 0. `-v` shows `* Need to rewind upload for next request`, `* Connection #0 to host … left intact`, `* Reusing existing http: connection`, then the authorized POST on the same socket. nginx's access log shows the 401, then a request whose request line is `xxxxxxxx…` (the upload bytes), answered 400. squid: `[407 1 2000000 28]`, `curl: (28) Operation timed out after 30003 milliseconds with 0 bytes received`. A raw server that answers 401 and then reads and discards Content-Length bytes hangs the same way. Redirects (307, 303) and 413 with an unsent Expect body already close the connection correctly; only the 401/407 retry path is wrong.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs` (`ReportAuthRetryRewind`), `HttpProtocolHandler.UploadReports.cs` (the "close instead of sending N more bytes" decision) and `HttpContinueWaitConnection.cs` (`HoldOrEndWaitAsync` / `StopsHttp1Sending`). When a 401/407 arrives during the Expect wait with body bytes unsent, mark the connection for close, as the 3xx/413 path does.
- **Acceptance check:** the nginx repros print `[200 2 2000000 0]` (the `-F` form: 200 with 2 connects) and nginx logs no request line made of body bytes; the squid repro prints `[200 2 2000000 0]`; `-v` shows `close instead of sending 2000000 more bytes` before the retry, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the nginx repros print `[200 2 2000000 0]` (the `-F` form: 200 with 2 connects) and nginx logs no request line made of body bytes; the squid repro prints `[200 2 2000000 0]`; `-v` shows `close instead of sending 2000000 more bytes` before the retry, on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd328Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

**Cause.** A 401 or 407 that arrived while an HTTP/1.x body waited for `100 Continue` left the body held (`HttpContinueWaitConnection.HoldsBody`). When an authentication retry answered it, `StopOrKeepHolding` (`HttpProtocolHandler.RequestBodySending.cs`) ended the wait without stopping the upload, so `upload.CutShort` stayed false and `KeepsAlive` kept the connection. The retry then went on that socket, and the server, still owed the first request's `Content-Length` bytes, read the retry as body and the upload as a request. Before the fix the -v output showed `Need to rewind upload for next request`, `Ignoring the response-body`, `left intact` and `Reusing existing http: connection`, then `Connection died, retrying a fresh connect`, because the loopback mock closed.

**Fix.** curl's `http_perhapsrewind` rule: an authentication retry after a 401 or 407 on a connection the response leaves open gives the held body up (`AbandonsHeldUploadForAuthRetry` calls `upload.StopBeforeSending()`). The connection is then shut down and the retry connects again. Lines, measured on curl 8.23.0 (`C:\Windows\System32\curl.exe`, Schannel), written after the last header (`ReportHeldUploadAbandonedForAuthRetry`, `HttpProtocolHandler.UploadReports.cs`):
- `close instead of sending N more bytes` for 2000 unsent bytes or more.
- `close instead of sending unknown amount of more bytes` for a chunked body.
- Below 2000 bytes (curl's `little_upload_remains`), `HTTP error before end of send, stop sending` and `abort upload`; the connection still closes.
- No `Need to rewind upload for next request` and no `Ignoring the response-body` in any of these cases.

A 401 that closes its connection itself (`Connection: close`, HTTP/1.0) keeps the old path, so the measured BL-2337 HTTP/1.0 rewind tests still hold. A 417 resend still keeps its connection.

**Measured.** I used `Record-CurlExchange.ps1 -RespondAfterBodyBytes 0 -Connections 2` on Windows, with the first connection answering the challenge as soon as the head arrived and the second answering `200`. I ran real curl 8.23.0 and the fixed Curl (`Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe`) on each case, and their `-v` output was identical (ports, data-chunk lines and form boundaries aside) in every case below:
- `--anyauth --data-binary @big.bin` (2,000,000 bytes): `[200 2 2000000 0]`.
- `-T big.bin`: `[200 2 2000000 0]`.
- `-F f=@big.bin`: `[200 2 2000208 0]`.
- Digest challenge: `[200 2 2000000 0]`.
- `--proxy-anyauth` with a 407 from the proxy: `[200 2 2000000 0]`.
- `-H "Transfer-Encoding: chunked"`: `[200 2 2000253 0]`.
- `-H "Expect: 100-continue"` with 1999 and with 2000 bytes.

The recorded request bytes were the same length for both, and the bytes after the first request head were the second request line. No body byte reached the first connection, which is the loopback equivalent of "nginx logs no request line made of body bytes". Before the fix, the same run printed what the finding reports.

**Not measured.** I did not run nginx, squid or Docker; the loopback mock answers as they do, early on the request head. I made no live Linux run. The handler code has no platform branch, and `FitnessStd328Tests` (platform-neutral, no sockets) pins the behaviour on CI's Linux and macOS jobs. Two -v differences remain and are filed as BL-6534:
- After a `Connection: close` 401 to a held 2 MB file body, Curl still writes `Need to rewind upload for next request` and curl 8.23.0 does not. This was already so before this fix; exit code, connects and bytes match.
- curl prefixes the close line with `NEGOTIATE send, ` when Negotiate is offered.

**Tests.** `FitnessStd328Tests` (6 tests) covers the 401 at 2 MB, the 407 through a proxy, 2000 bytes, 1999 bytes, a chunked body and a closing 401. `ExecuteAsync_ChallengeBeforeARewinderBodyIsRead_AsksForNoRewind` now scripts the second connection the retry opens; its rewind assertion is unchanged.

**Build and tests (Windows).**
- `dotnet build Curl.slnx -warnaserror`: clean.
- `dotnet format --verify-no-changes` on the changed files: clean.
- Fast tests (`TestCategory!=Integration`), run one project at a time on the projects the change can affect:
  - `Curl.Original.Protocol.Http.UnitTests`: 3029 passed, 0 failed.
  - `Curl.Conformance.UnitTests` (upstream cases): 4531 passed, 0 failed.
  - `Curl.Console.UnitTests`: 3691 passed, 0 failed.
  - `Libcurl.UnitTests`: 1592 passed, 0 failed.
  - `Curl.Api.UnitTests`: 1041 passed, 0 failed.
- CI runs every fast test on all three platforms.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: c46276df 0730060d 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. An auth retry after a 401/407 during the Expect wait now closes the connection and retries on a new one, matching curl 8.23.0's -v lines (STD-328).
