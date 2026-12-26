---
id: BL-7389
title: Word a reset under -k as curl does on Windows when the server asked for no client certificate
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-25
completed:
---
# BL-7389 — Word a reset under -k as curl does on Windows when the server asked for no client certificate

## Goal

On Windows, a server that resets a TLS 1.3 connection after the handshake and before its first byte ends `curl -k` with `Recv failure: Connection was reset`, as curl 8.24.0 does, unless it asked for a client certificate.

## Context

Measured by session lane 6 on 2026-12-25 on Windows during BL-7357, against a server on the same computer that sends its TLS 1.3 flight and resets the connection 1 s or 3 s later, as a server and as an HTTPS proxy. curl 8.24.0 (Schannel) is exit 56, `Recv failure: Connection was reset`, with `-k` and with `--cacert`. Curl is the same with `--cacert`, but with `-k` it says `Recv failure: Connection was aborted`. The build from before BL-7357 does so too. `openssl s_client -msg` shows that the server sends no CertificateRequest.

Read in the code, not proven: the text is the one for a server that refused a client certificate (`TlsFailureMessages.EndedBySocketAfterRefusal`). `SslStreamTlsProvider` takes any call of `LocalCertificateSelectionCallback` as such a request, but .NET also calls it before the handshake, with no remote certificate. The same flag starts the read-ahead of `ReadAheadForRefusalAlert`. When that first call already chooses a certificate (`--cert`), there may be no second call, so the presence of a remote certificate alone may not be enough.

## Acceptance criteria

- [ ] Curl gives curl 8.24.0's exit code and message in the case above, with and without `-k`, over TLS 1.2 and TLS 1.3.
- [ ] A server that asks for a client certificate and refuses it still ends as curl 8.24.0 does, with and without `--cert` (STD-192, STD-253), measured again.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
