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

- [x] Curl gives curl 8.24.0's exit code and message in the case above, with and without `-k`, over TLS 1.2 and TLS 1.3.
- [ ] A server that asks for a client certificate and refuses it still ends as curl 8.24.0 does, with and without `--cert` (STD-192, STD-253), measured again.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in 8b27a9990b (CI passed): a request is now a call of the selection callback that has the server's certificate, or a client certificate that was sent (`IsMutuallyAuthenticated`, for .NET on Linux, which calls once when `--cert` already chose one; probed on Windows and Linux). The OpenSSL build's judgement of a failed handshake still takes "the callback ran at all". No ADR: it matches measured curl.
- Test `ServerRequestedClientCertificate_AfterTheHandshake_IsWhetherTheServerAsked`: its two "not asked" rows failed before the fix. Networking tests 7672 passed, 39 skipped, also after the rebase; the gates run, which runs every referencing test project, passed with 0 failing members.
- Criterion 1, measured on 2026-12-26 with curl 8.24.0 (Schannel, the Git for Windows 2.98.0-rc2 PortableGit) against a loopback .NET server resetting without a FIN, as a server and as an HTTPS proxy, TLS 1.2 and 1.3, with `-k` and with a CA file: at 8 s after the handshake all 16 cases match (56 `Recv failure: Connection was reset`). At 3 s all `-k` cases match; 3 CA-file cases differed only in curl saying 55 `Send failure` (it sent after the reset, the computer being loaded).
- Criterion 2 is still open. The fix cannot change these cases on Windows (when the server asks, the callback is called with its certificate, so the flag is as before), but Curl does not match curl in all of them. Matching: `openssl s_server -Verify 1 -verify_return_error` with no `--cert`, TLS 1.2 with and without `-k`, TLS 1.3 with `-k`. Differing, no `--cert`: the same s_server, TLS 1.3 with `--cacert` (curl 56 `Recv failure: Connection was aborted`, Curl 56 `SEC_E_ILLEGAL_MESSAGE`, one run); a .NET server that rejects in its validation callback and resets 0, 3 or 8 s later (for example TLS 1.2: curl 56 `SEC_E_DECRYPT_FAILURE`, Curl 56 `SEC_E_CERT_UNKNOWN` with `-k` and `SEC_E_ILLEGAL_MESSAGE` with `--cacert`). With `--cert` nothing was proved: the reference curl mostly could not use the client certificate made with Git's `openssl pkcs12 -export` (`SEC_E_ALGORITHM_MISMATCH`, `SEC_E_INTERNAL_ERROR`).
- Next step: make a client certificate Schannel curl accepts (see how STD-192 and STD-253 did), measure the refusal cases again on an idle computer against s_server and a Python-like server, and compare Curl built before 8b27a9990b to confirm each difference is older than the fix.

## Log

- 2026-12-25: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
- 2026-12-26: Doing -> Backlog. Fix pushed (8b27a9990b); the refused-client-certificate criterion is not yet met, see Notes.
- 2026-12-26: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
