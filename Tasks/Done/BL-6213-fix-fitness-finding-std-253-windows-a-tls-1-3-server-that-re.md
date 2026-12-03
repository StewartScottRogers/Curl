---
id: BL-6213
title: Fix fitness finding STD-253: Windows: a TLS 1.3 server that requires a client certificate gives different error text (same exit 56)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Curl.Networking.UnitTests/TlsClientCertificateRequiredReceiveTextTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6213 — Fix fitness finding STD-253: Windows: a TLS 1.3 server that requires a client certificate gives different error text (same exit 56)

## Goal

STD-253 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows: a TLS 1.3 server that requires a client certificate gives different error text (same exit 56). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** HTTPS client-certificate failure reporting, Windows build.
- **Server:** a Python `ssl` server on `127.0.0.1:41200`, `verify_mode=CERT_REQUIRED`, TLS 1.3 enabled, any server certificate trusted via `--cacert` (here a leaf under `ncDnsExcl.pem`).
- **Repro:** `curl -sS --ssl-no-revoke --cacert ncDnsExcl.pem https://localhost:41200/` (also with `--ssl-auto-client-cert`).
- **Expected (REF1 8.22):** `curl: (56) Recv failure: Connection was aborted`, exit 56, in both forms.
- **Actual (.NET Windows):** exit 56 with `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - …`; with `--ssl-auto-client-cert`: `curl: (56) Failure when receiving data from the peer`. With `--tls-max 1.2` both builds give the same exit 35.
- **Likely location:** the post-handshake receive-error mapping in the port's Schannel read path (`Curl.Tls` / `Curl.Networking`): the TLS 1.3 post-handshake alert is reported as a TLS error instead of the socket-abort text.
- **Acceptance check:** both commands print exactly `curl: (56) Recv failure: Connection was aborted` and exit 56.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both commands print exactly `curl: (56) Recv failure: Connection was aborted` and exit 56.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/TlsClientCertificateRequiredReceiveTextTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured with curl 8.23.0 Schannel (Git for Windows) against WSL `openssl s_server -tls1_3 -Verify 1` (and a variant with -CAfile -verify_return_error so a presented client certificate is refused): with the server certificate verified (`--cacert`, with or without `--ssl-no-revoke`, with or without `--ssl-auto-client-cert`) curl prints `curl: (56) Recv failure: Connection was aborted`; under `-k` it prints `schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE ...` (STD-192, unchanged). With a TLS 1.2-only server both builds give exit 35. The deciding factor is peer verification, not the TLS version or the auto-cert option.
- Fix: `TlsFailureMessages.AlertReadFailure` and `SchannelHandBuiltAlertReadFailure` take `peerVerified` (the hand-built one replaces `automaticClientCertificate`); `SslStreamConnection.PeerVerified` and the hand-built provider pass `!Insecure`. Tests: `TlsClientCertificateRequiredReceiveTextTests` (platform-neutral, pure text mapping) and one connection-level case in `Std192ClientCertificateRefusalTests`.
- Not reproduced: the finding's `--ssl-auto-client-cert` "Failure when receiving data from the peer" no longer appears on this branch (now `Recv failure: Connection was aborted`). Remaining known gap, outside this finding: `-k --ssl-auto-client-cert` against a server that refuses the presented certificate prints the aborted text where 8.23.0 prints the SEC_E_ILLEGAL_MESSAGE text.
- Networking fast tests: 5195 passed, 35 skipped, 0 failed; whole-solution `dotnet build` clean.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: dd420679 ab40ad62 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. STD-253 fixed: Schannel text for a TLS 1.3 client-certificate refusal is the aborted-read text when the peer is verified; tests pass
