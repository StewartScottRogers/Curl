# ADR-1711: A certificate_required alert is exit 98, and both TLS clients read certificate alerts alike

- Status: Accepted
- Date: 2026-12-22
- Task: BL-6997 (fitness finding STD-526)
- Decided by Claude under Stewart's delegation.
- Extends [ADR-1673](ADR-1673-a-servers-certificate-expired-alert-is-exit-60-in-the-openssl-build.md).

## Context

Measured with `curlimages/curl:8.24.0` (OpenSSL 3.5.10, 2026-12-22) against a server that answers the ClientHello with a
fatal alert: alert 45 (`certificate_expired`) is exit 60, `SSL certificate verification failed`; alert 116
(`certificate_required`) is exit 98, `TLS cert problem: error:0A00045C:SSL routines::tlsv13 alert certificate required`,
with that line under `-v` too; alerts 40, 42, 44 and 48 are exit 35. Curl on Linux gave exit 35 for both on the `SslStream`
client, and exit 35 for 116 on the hand-built one, which `-v` selects (ADR-0985), so `-v` changed the exit code of 45.

## Decision

In the OpenSSL build both clients give the two received alerts curl's exit code and line. `TlsFailureMessages` recognises
them by OpenSSL's reason code (`error:0A000415:`, `error:0A00045C:`), not by wording, which differs between OpenSSL
releases, and the exit code follows from the line. The exit 98 line is echoed under `-v`, as curl's is. The Schannel build
is unchanged, and so is an alert that arrives after the handshake (exit 56).

.NET on macOS does not run its `SslStream` handshake on OpenSSL, so its exceptions are not expected to carry these error
strings; the `SslStream` client there keeps exit 35 for both alerts. This was not measured on macOS.
