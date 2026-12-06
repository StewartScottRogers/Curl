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
completed: 2026-12-06
---
# BL-6474 — Check a write reset by a TLS 1.3 certificate-required alert on direct HTTPS and forwarded HTTPS-proxy requests (Linux)

## Goal

On Linux, a direct `https://` request, and a plain `http://` request forwarded through an HTTPS proxy, to a TLS 1.3 server that requires a client certificate, gets none, sends its `certificate_required` alert and resets the connection, fail with the exit code and stderr line curl 8.23.0 gives.

## Context

From STD-310 (BL-6444): the outside fitness review saw Curl's Linux build give `curl: (55) Send failure: Connection reset by peer` for the forwarded and the direct case, and gave no curl result for either. BL-6444 fixed only the CONNECT path (`HttpProxyTunnelRequestSender`: a failed write reads once for a pending alert, exit 56 with the alert text). curl 8.23.0's OpenSSL build fails the CONNECT path with `OpenSSL SSL_read: ... tlsv13 alert certificate required, errno 0`, exit 56, and probably does the same when the request's own write is reset; measure that first.

How to measure (BL-6444 Notes): Docker, `openssl s_server -tls1_3 -Verify 1` (alpine/openssl:3.5.9) behind a C# relay (`dotnet run relay.cs` in mcr.microsoft.com/dotnet/sdk:11.0) that, once s_server closes after its alert, closes the client with SO_LINGER 0; curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`; Curl as a self-contained linux-musl-x64 non-AOT publish run in the same image. No Python.

Where to start: the HTTP handler's request write and `SslStreamConnection.WriteAsync`; reuse the pending-alert read of `HttpProxyTunnelRequestSender` if the answer is the alert.

## Acceptance criteria

- [x] Notes record curl 8.23.0's exit code and stderr line for the direct and the forwarded case, measured as described in Context.
- [x] Where Curl differs, it now gives curl's exit code and stderr line for both cases, pinned by a focused unit test in the fixed library's `.UnitTests` project; where it already matches, the task says so in Notes and changes no code.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured (2026-12-06, Docker, Linux): `openssl s_server -tls1_3 -Verify 1` (alpine/openssl:3.5.9) behind the BL-6444 C# relay (resets the client after the alert), reached as `proxy:21101`; 5 runs each. Direct `curl -sS -o /dev/null --cacert root.pem https://proxy:21101/` and forwarded `curl -sS -o /dev/null --cacert root.pem -x https://proxy:21101 --proxy-cacert root.pem http://origin.test/`:
  - curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`): 5/5 both cases, exit 56, `curl: (56) OpenSSL SSL_read: OpenSSL/4.1.1: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0`.
  - Curl before (self-contained linux-musl-x64 non-AOT publish of the BL-6444 tree, same image): 5/5 both cases, exit 55, `curl: (55) Send failure: Broken pipe`.
  - Curl after: 5/5 both cases, exit 56, `curl: (56) OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0` (the OpenSSL version in the text is the runtime's, as in BL-6444).
- Cause: `HttpConnectionSend.WriteAsync` and `FlushAsync` turned the refused write into exit 55 without looking at the alert waiting on the socket; curl's OpenSSL build meets it first.
- Fix: on a socket-error send failure of a secure, non-HTTP/2/3 connection, they read once for a pending alert (`MissingCloseNotifyException`, worded as in BL-6444) and fail with exit 56 and its text; else the exit 55 send failure stands. Pinned by `HttpConnectionSendPendingAlertTests` in `Curl.Original.Protocol.Http.UnitTests` (platform-neutral, scripted connections). The file in `touches` (`SslStreamConnection.cs`) needed no change: its read already words the alert.
- Windows (2026-12-06, `C:\Windows\System32\curl.exe` 8.23.0 Schannel, relay published on localhost:21101): direct (`--ssl-no-revoke --cacert root.pem`) exit 56 `Recv failure: Connection was aborted`; forwarded (`-x https://localhost:21101 --proxy-insecure`, as the revocation check of the proxy certificate fails otherwise) exit 56 `schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) ...`. Curl on Windows gives the identical lines in both cases already, so nothing changed there.
- Not verified: macOS; curl's exit 55 fallback when no alert is pending; HTTP/2 and HTTP/3 connections (left untouched).

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 51c2157f a1ae0553 722cb6df efc6e1b7.
- 2026-12-06: Doing -> Done. curl 8.23.0 gives exit 56 with the alert for a reset request write; HttpConnectionSend now reads the pending alert as BL-6444 does for CONNECT
