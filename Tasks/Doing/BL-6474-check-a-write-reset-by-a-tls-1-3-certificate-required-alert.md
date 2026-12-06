---
id: BL-6474
title: Check a write reset by a TLS 1.3 certificate-required alert on direct HTTPS and forwarded HTTPS-proxy requests (Linux)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs]
requirement: none
created: 2026-12-06
completed:
---
# BL-6474 — Check a write reset by a TLS 1.3 certificate-required alert on direct HTTPS and forwarded HTTPS-proxy requests (Linux)

## Goal

On Linux, a direct `https://` request, and a plain `http://` request forwarded through an HTTPS proxy, to a TLS 1.3 server that requires a client certificate, gets none, sends its `certificate_required` alert and resets the connection, fail with the exit code and stderr line curl 8.23.0 gives.

## Context

From STD-310 (BL-6444): the outside fitness review saw Curl's Linux build give `curl: (55) Send failure: Connection reset by peer` for the forwarded and the direct case, and gave no curl result for either. BL-6444 fixed only the CONNECT path (`HttpProxyTunnelRequestSender`: a failed write reads once for a pending alert, exit 56 with the alert text). curl 8.23.0's OpenSSL build fails the CONNECT path with `OpenSSL SSL_read: ... tlsv13 alert certificate required, errno 0`, exit 56, and probably does the same when the request's own write is reset; measure that first.

How to measure (BL-6444 Notes): Docker, `openssl s_server -tls1_3 -Verify 1` (alpine/openssl:3.5.9) behind a C# relay (`dotnet run relay.cs` in mcr.microsoft.com/dotnet/sdk:11.0) that, once s_server closes after its alert, closes the client with SO_LINGER 0; curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`; Curl as a self-contained linux-musl-x64 non-AOT publish run in the same image. No Python.

Where to start: the HTTP handler's request write and `SslStreamConnection.WriteAsync`; reuse the pending-alert read of `HttpProxyTunnelRequestSender` if the answer is the alert.

## Acceptance criteria

- [ ] Notes record curl 8.23.0's exit code and stderr line for the direct and the forwarded case, measured as described in Context.
- [ ] Where Curl differs, it now gives curl's exit code and stderr line for both cases, pinned by a focused unit test in the fixed library's `.UnitTests` project; where it already matches, the task says so in Notes and changes no code.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 51c2157f a1ae0553 722cb6df efc6e1b7.
