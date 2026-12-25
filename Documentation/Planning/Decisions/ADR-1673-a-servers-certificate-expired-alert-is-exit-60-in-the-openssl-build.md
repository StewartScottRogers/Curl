# ADR-1673: A server's certificate_expired alert is exit 60 in the OpenSSL build

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6971 (found by BL-6911)
- Decided by Claude under Stewart's delegation.

## Context

Measured with curl 8.24.0 on OpenSSL 3.5.10 (`curlimages/curl:8.24.0`, 2026-12-19) by answering its ClientHello with a
fatal alert record (`15 03 03 00 02 02 NN`): alerts 42, 43, 44, 46 and 48 end with exit 35 and
`TLS connect error: error:...:SSL routines::<alert text>`. Alert 45 (`certificate_expired`) ends with exit 60, and curl
prints `curl: (60) SSL certificate verification failed` (plus the usual `More details here` block); under `-v` the trace is
`TLSv1.3 (IN), TLS alert, certificate expired (557):` then `* SSL certificate verification failed`, with no
`TLS connect error` line. The hand-built client reported exit 35 with the OpenSSL error string.

## Decision

In the OpenSSL build a `certificate_expired` alert the server sent is exit 60 (`PeerFailedVerification`) with the message
`SSL certificate verification failed`; every other alert stays as it was. `TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode`
and `OpenSslHandBuiltHandshakeFailure` hold the rule; `HandBuiltTlsProvider` asks it. The Schannel build is unchanged
(exit 35 for the alert, as measured by STD-331 for the other alerts), and is pinned by a test through the `SchannelBuild` seam.
