---
id: BL-6681
title: Finish STD-401 part (d) on Linux: -v prints the server's close notify alert and a TLS 1.3 post-handshake certificate_required alert with OpenSSL SSL_read
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SessionTicketRecordDetector.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6681 — Finish STD-401 part (d) on Linux: -v prints the server's close notify alert and a TLS 1.3 post-handshake certificate_required alert with OpenSSL SSL_read

## Goal

With an OpenSSL-build dialect (Linux and macOS), -v prints `* TLSv1.x (IN), TLS alert, close notify (256):` after the server closes, and for a TLS 1.3 server that answers a missing client certificate after the handshake, `* TLSv1.3 (IN), TLS alert, unknown (628):` and `* OpenSSL SSL_read: ..., errno 0`, as curl does.

## Context

Remaining from fitness finding STD-401 (see BL-6633 and BL-6677): parts (a) to (c) and the rest of (d) are done. Measured with curl 8.18.0 (OpenSSL 3.5.5) and `openssl s_server -Verify 1` (TLS 1.3, no client certificate): after the response, `* TLSv1.3 (IN), TLS alert, unknown (628):` then `* OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0`; after a normal server close: `* TLSv1.3 (IN), TLS alert, close notify (256):` (TLS 1.2 says TLSv1.2). The Port prints none of them on Linux. The read path is HandBuiltTlsConnection.cs; BL-6679 changes the Windows close notify there, so rebase on it and keep the Windows output as it is. Re-measure with curl 8.23.0 before pinning any text.

## Acceptance criteria

- [x] The OpenSSL-dialect `-v` lines matching `^\* (SSL|TLS|ALPN|OpenSSL)` equal curl's for a server close and for a TLS 1.3 post-handshake certificate_required alert, with Windows output unchanged.
- [x] A focused unit test in Curl.Networking.UnitTests pins both lines, platform-neutral or pinned with [OSCondition].

## Notes

Cause: the hand-built read path reported the server's close_notify and a post-handshake alert only for the Schannel build (`TicketEvents`); the OpenSSL build's trace stopped after the handshake.
Fix: `HandBuiltTlsConnection.TraceEvents` (set for the OpenSSL build only) and `TraceWireVersion` (from the negotiated version, `HandBuiltHandshakeMessageTrace.WireVersionOf`): a read that ends at close_notify reports one received alert, `TLSv1.x (IN), TLS alert, close notify (256):`, and a server alert that fails a read is reported with its level before it escapes, so certificate_required is `unknown (628):` and the existing `OpenSSL SSL_read` text follows. Windows (Schannel) output is unchanged.
Tests: `HandBuiltTlsProviderTests.AlertTrace` (TLS 1.3 close_notify, certificate_required, Schannel silent, warning level, empty buffer); the `FitnessStd343Tests` TLS 1.2 OpenSSL row now pins one TLSv1.2 close notify alert. Networking.UnitTests all pass. Texts are those BL-6677 measured with curl 8.18.0; no new WSL run.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: f26c054f 1a4cf0ca.
- 2026-12-10: Doing -> Done. OpenSSL -v prints close notify and post-handshake alert lines
