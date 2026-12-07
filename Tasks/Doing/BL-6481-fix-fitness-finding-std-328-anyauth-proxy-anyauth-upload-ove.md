---
id: BL-6481
title: Fix fitness finding STD-328: `--anyauth`/`--proxy-anyauth` upload over 1 MiB: after an early 401/407 the connection is reused without being closed, so the server reads the retry as body and the upload bytes as a new request
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd328Tests.cs]
model: opus
requirement: none
created: 2026-12-07
completed:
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

- [ ] the nginx repros print `[200 2 2000000 0]` (the `-F` form: 200 with 2 connects) and nginx logs no request line made of body bytes; the squid repro prints `[200 2 2000000 0]`; `-v` shows `close instead of sending 2000000 more bytes` before the retry, on Windows and Linux.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd328Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: c46276df 0730060d 06ae493a efc6e1b7.
