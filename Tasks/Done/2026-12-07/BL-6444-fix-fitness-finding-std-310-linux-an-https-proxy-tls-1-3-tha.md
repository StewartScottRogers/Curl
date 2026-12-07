---
id: BL-6444
title: Fix fitness finding STD-310: Linux: an HTTPS proxy (TLS 1.3) that requires a client certificate, when none is sent: the CONNECT path exits 2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/DeferredConnectSocketStream.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd310Tests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnelRequestSender.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6444 — Fix fitness finding STD-310: Linux: an HTTPS proxy (TLS 1.3) that requires a client certificate, when none is sent: the CONNECT path exits 2

## Goal

STD-310 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Linux: an HTTPS proxy (TLS 1.3) that requires a client certificate, when none is sent: the CONNECT path exits 2. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-310`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (5 runs each) · **Area:** HTTPS proxy and TLS client certificates, Linux build
- **Server:** a Python `ssl` proxy (about 50 lines) on `localhost:21101`: TLS 1.3, `verify_mode=CERT_REQUIRED`; it reads the request head and on CONNECT opens the upstream and pipes both ways. A TLS origin on `localhost:21001` under the same `root.pem`.
- **Repro (WSL):** `curl-port -sS -o /dev/null --proxy-cacert root.pem --cacert root.pem -x https://localhost:21101 https://localhost:21001/`
- **Expected (WSL curl 8.18):** usually `curl: (56) OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0`, exit 56 (sometimes 55 because of a race, never 2).
- **Actual:** `curl: (2) Unable to write data to the transport connection: Connection reset by peer.`, exit 2, on every run. Forwarded (`http://h/` through the proxy) or direct, the port gives `curl: (55) Send failure: Connection reset by peer`. Against `openssl s_server -Verify 1` the port matches curl (56).
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/DeferredConnectSocketStream.cs`, `WriteAsync`, throws an `IOException` that the proxy-tunnel request path maps to exit 2. Read any pending TLS alert before reporting a send failure.
- **Acceptance check:** the repro exits 56 (55 at worst), never 2, and stderr names the `certificate required` alert.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 56 (55 at worst), never 2, and stderr names the `certificate required` alert.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd310Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: `TcpConnector.RequestTunnelAsync` captured any exception from the CONNECT's write and
  `CloseUnopenedTunnelAsync` rethrew it, so a write the socket refused (the proxy's reset after its
  `certificate_required` alert) escaped to `UnhandledExceptionGuard` as exit 2. It was not
  `DeferredConnectSocketStream` (only the Darwin fast-open path uses it); the Linux text came from
  `NetworkStream` under `SslStream`.
- Fix: new `HttpProxyTunnelRequestSender.SendAsync` writes the CONNECT; a write failing with a socket
  error reads once for a pending TLS alert (`MissingCloseNotifyException`, which `SslStreamConnection`
  already words as `OpenSSL SSL_read: ... tlsv13 alert certificate required, errno 0`) and fails the
  tunnel with it, exit 56; with no alert it fails as `Send failure: <errno text>`, exit 55.
- Measured (2026-12-06, Docker, Linux): proxy = `openssl s_server -accept 21102 -tls1_3 -Verify 1`
  (alpine/openssl:3.5.9) behind a C# relay (`dotnet run relay.cs` in mcr.microsoft.com/dotnet/sdk:11.0,
  scratchpad only) that forwards both ways and, once s_server closes after its alert, closes the client
  with SO_LINGER 0 (the Python mock's abrupt reset). Repro
  `curl -sS -o /dev/null --proxy-cacert root.pem --cacert root.pem -x https://proxy:21101 https://origin:21001/`:
  curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`) 5/5 `curl: (56) OpenSSL SSL_read: OpenSSL/4.1.1:
  error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0`. Curl before the fix
  (self-contained linux-musl-x64 publish of this branch, non-AOT, run in the same image) 5/5
  `curl: (2) Unable to write data to the transport connection: Broken pipe.`; after the fix 5/5
  `curl: (56) OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate
  required, errno 0`. Direct to s_server (no relay) both curl and Curl gave the same 56 before the fix.
- Not verified: the exit 55 fallback against real curl (curl's race wording for SSL_write may differ);
  macOS; the Windows build through such a proxy (the change only replaces an exit 2 crash there).
  The forwarded/direct `Send failure` (55) the finding mentions in passing is not this task's criterion.

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 1d3c3ebf b6f843d5 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. CONNECT write reset now reads the pending TLS alert: exit 56 with certificate required, as curl 8.23.0 on Linux
