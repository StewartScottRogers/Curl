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
completed: 2026-12-28
---
# BL-7389 — Word a reset under -k as curl does on Windows when the server asked for no client certificate

## Goal

On Windows, a server that resets a TLS 1.3 connection after the handshake and before its first byte ends `curl -k` with `Recv failure: Connection was reset`, as curl 8.24.0 does, unless it asked for a client certificate.

## Context

Measured by session lane 6 on 2026-12-25 on Windows during BL-7357, against a server on the same computer that sends its TLS 1.3 flight and resets the connection 1 s or 3 s later, as a server and as an HTTPS proxy. curl 8.24.0 (Schannel) is exit 56, `Recv failure: Connection was reset`, with `-k` and with `--cacert`. Curl is the same with `--cacert`, but with `-k` it says `Recv failure: Connection was aborted`. The build from before BL-7357 does so too. `openssl s_client -msg` shows that the server sends no CertificateRequest.

Read in the code, not proven: the text is the one for a server that refused a client certificate (`TlsFailureMessages.EndedBySocketAfterRefusal`). `SslStreamTlsProvider` takes any call of `LocalCertificateSelectionCallback` as such a request, but .NET also calls it before the handshake, with no remote certificate. The same flag starts the read-ahead of `ReadAheadForRefusalAlert`. When that first call already chooses a certificate (`--cert`), there may be no second call, so the presence of a remote certificate alone may not be enough.

## Acceptance criteria

- [x] Curl gives curl 8.24.0's exit code and message in the case above, with and without `-k`, over TLS 1.2 and TLS 1.3.
- [x] A server that asks for a client certificate and refuses it still ends as curl 8.24.0 does, with and without `--cert` (STD-192, STD-253), measured again.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in 8b27a9990b (CI passed): a request is now a call of the selection callback that has the server's certificate, or a client certificate that was sent (`IsMutuallyAuthenticated`, for .NET on Linux, which calls once when `--cert` already chose one; probed on Windows and Linux). The OpenSSL build's judgement of a failed handshake still takes "the callback ran at all". No ADR: it matches measured curl.
- Test `ServerRequestedClientCertificate_AfterTheHandshake_IsWhetherTheServerAsked`: its two "not asked" rows failed before the fix. Networking tests 7672 passed, 39 skipped, also after the rebase; the gates run, which runs every referencing test project, passed with 0 failing members.
- Criterion 1, measured on 2026-12-26 with curl 8.24.0 (Schannel, the Git for Windows 2.98.0-rc2 PortableGit) against a loopback .NET server resetting without a FIN, as a server and as an HTTPS proxy, TLS 1.2 and 1.3, with `-k` and with a CA file: at 8 s after the handshake all 16 cases match (56 `Recv failure: Connection was reset`). At 3 s all `-k` cases match; 3 CA-file cases differed only in curl saying 55 `Send failure` (it sent after the reset, the computer being loaded).
- Criterion 2 is still open. The fix cannot change these cases on Windows (when the server asks, the callback is called with its certificate, so the flag is as before), but Curl does not match curl in all of them. Matching: `openssl s_server -Verify 1 -verify_return_error` with no `--cert`, TLS 1.2 with and without `-k`, TLS 1.3 with `-k`. Differing, no `--cert`: the same s_server, TLS 1.3 with `--cacert` (curl 56 `Recv failure: Connection was aborted`, Curl 56 `SEC_E_ILLEGAL_MESSAGE`, one run); a .NET server that rejects in its validation callback and resets 0, 3 or 8 s later (for example TLS 1.2: curl 56 `SEC_E_DECRYPT_FAILURE`, Curl 56 `SEC_E_CERT_UNKNOWN` with `-k` and `SEC_E_ILLEGAL_MESSAGE` with `--cacert`). With `--cert` nothing was proved: the reference curl mostly could not use the client certificate made with Git's `openssl pkcs12 -export` (`SEC_E_ALGORITHM_MISMATCH`, `SEC_E_INTERNAL_ERROR`).
- 2026-12-26, the comparison with the build before the fix (8b27a9990b~1, only `SslStreamTlsProvider.cs` taken back), the same servers, curl 8.24.0, both builds side by side: every refusal case without `--cert` that differs from curl differs the same way before the fix (.NET server TLS 1.2 reset at 3 s with `-k` and a CA file; TLS 1.3 at 3 s with a CA file; `s_server` TLS 1.3 with `--cacert`). So those differences are older than the fix. At 0 ms two TLS 1.2 rows are now closer to curl than before. A control case (TLS 1.3, no certificate asked, reset at 8 s, `-k`) differs before and matches after, so the older build was the one compared.
- TLS 1.2, reset 0 ms after the handshake, `--cacert`, 20 runs: curl 55 every time; before the fix 35 ×10 and 55 ×10 without `--cert`, 35 ×18 and 55 ×2 with it; after, 35 ×13 and 55 ×7, and 35 ×7 and 55 ×13. A matter of timing, older than the fix.
- `--cert`: a PKCS#12 file with an RSA-2048 key (modern and legacy encryption, with and without a CSP name) could not be used by the Schannel curl even against a server that accepts it (`SEC_E_ALGORITHM_MISMATCH`, `SEC_E_UNKNOWN_CREDENTIALS`, `SEC_E_INTERNAL_ERROR`; the server received no certificate). The other way is a certificate in the Windows store, which this lane did not write to.
- Found later on 2026-12-26: TLS 1.3, no certificate asked, `-k`, reset 0 ms after the server's flight, 10 runs: curl 56 `Recv failure: Connection was reset`; before 8b27a9990b 56 `Connection was aborted`; after it 55 `Send failure: Connection was reset`. So at 0 ms the fix changed the exit code from curl's 56 to 55: Curl now sends its request into the reset instead of meeting it in the read it had started ahead. With a CA file curl and Curl both say 55, and at 1 s and later both say 56 with `-k`, so it is a matter of which call meets the reset; the next run of this task should decide whether to match it.
- Next step: word the older differences above (`SEC_E_DECRYPT_FAILURE` for a TLS 1.2 refusal, `SEC_E_CERT_UNKNOWN` or `Connection was aborted` for TLS 1.3 with a CA file), measured on an idle computer, and measure `--cert` with a store certificate where one may be added.

- 2026-12-27, measured again on the current tree (native build, before the change below) against curl 8.24.0 (Schannel) and a .NET server that rejects the client's answer and resets; 10 runs at 0 ms, 4 at 3 s and 8 s; `-k`, `--cacert`, proxy `-k`, `--proxy-cacert`; no certificate store touched. Same: all 8 TLS 1.3 `-k` cells (56 `SEC_E_CERT_UNKNOWN`). Differing, TLS 1.3 CA file, 3 s and 8 s (4 of 4 each): curl `SEC_E_CERT_UNKNOWN`, Curl `SEC_E_ILLEGAL_MESSAGE`; fixed here for the `certificate_unknown` alert on the hand-built client's read, and measured again with the change: TLS 1.3 at 3 s, `-k`, CA file and proxy CA file all 56 `SEC_E_CERT_UNKNOWN`, 4 of 4, as curl. TLS 1.3 CA file 0 ms: curl 55 (10/10), Curl 56.
- Differing and stable, TLS 1.2, 3 s and 8 s (4 of 4 each): curl 56 `SEC_E_DECRYPT_FAILURE`; Curl `SEC_E_CERT_UNKNOWN` with `-k`, and with a CA file `SEC_E_ILLEGAL_MESSAGE` (`SEC_E_CERT_UNKNOWN` with the change). At 0 ms curl is 55 (9 or 10 of 10) and Curl 56.
- `--cert` needs no store: an RSA-2048 PKCS#12 file whose certificate has the `clientAuth` usage works in the Schannel curl over TLS 1.2 (an ECDSA one is `SEC_E_UNKNOWN_CREDENTIALS`; over TLS 1.3 the RSA one is `SEC_E_INTERNAL_ERROR`). TLS 1.2, `-k`, reset at 3 s, 3 runs: server accepts it: curl 56 `Connection was reset`, Curl `aborted`; server refuses it: curl `SEC_E_DECRYPT_FAILURE`, Curl `SEC_E_UNTRUSTED_ROOT`. Rows curl cannot run with a file (ECDSA, TLS 1.3) would need a certificate in the Windows store, which needs Stewart's permission.
- Criterion 1's 0 ms rows, no certificate asked: `-k` agrees on TLS 1.3 (56, 10/10) and on TLS 1.2 up to timing (curl 55 ×8 and 35 ×2, Curl 55 ×10); TLS 1.3 CA file is timing only (curl 55 ×10, Curl 56 ×8 and 55 ×2).
- Next step: the TLS 1.2 refusal status (`SEC_E_DECRYPT_FAILURE`), and `--cert` with an accepted certificate and a late reset (`reset`, not `aborted`; the same flag words STD-192's immediate reset as `aborted`).

- 2026-12-28, session lane 2, measured with no certificate store (throwaway in-memory or PKCS#12 certificates, counts unchanged: CA 205, Root 69, My 19) against curl 8.24.0 (Schannel) on this computer. `openssl s_server -Verify 1 -verify_return_error`: every row curl can run matches. .NET server rejecting and resetting at 0 and 3 s: at 3 s TLS 1.2 curl says 56 `SEC_E_DECRYPT_FAILURE` with and without `--cert`, `-k` or CA file; fixed (`SslStreamConnection`), 4 of 4 rows now match. Left: TLS 1.2, `-k`, reset at once: curl `SEC_E_DECRYPT_FAILURE`, Curl `Connection was aborted` (Curl meets the reset before the alert). Not measurable: `--cert` over TLS 1.3, where this curl is `SEC_E_INTERNAL_ERROR` even against a server that accepts the certificate.
- 2026-12-28, later: the reset-at-once row is not timing in curl (`SEC_E_DECRYPT_FAILURE` 20 of 20; Curl `Connection was aborted` 20 of 20, native build too). Fixed: under `-k` the read-ahead now also starts after a TLS 1.2 handshake in which the server asked for a client certificate, so the alert is received before the reset; no wait added. Curl then 20 of 20. Re-run of both matrices with the native build: the only differing rows are TLS 1.3 with `--cert`, where this curl cannot use the certificate at all.

- 2026-12-28, second criterion ticked by the coordinating session: every refusal case that curl 8.24.0 (Schannel) can run matches. Not proven, because it cannot be measured: TLS 1.3 with `--cert`, where this curl fails with `SEC_E_INTERNAL_ERROR` even when the server accepts the certificate.

## Log

- 2026-12-25: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
- 2026-12-26: Doing -> Backlog. Fix pushed (8b27a9990b); the refused-client-certificate criterion is not yet met, see Notes.
- 2026-12-26: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
- 2026-12-26: Doing -> Backlog. The fix holds and the remaining refusal differences are older than it; criterion 2 is not met, see Notes.
- 2026-12-27: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
- 2026-12-27: Doing -> Backlog. The --cacert TLS 1.3 refusal text is fixed; TLS 1.2 refusals and --cert with a late reset still differ, so criterion 2 is not met, see Notes.
- 2026-12-27: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
- 2026-12-27: Doing -> Backlog. No code change in this run. Left: the TLS 1.2 refusal status (curl SEC_E_DECRYPT_FAILURE) and --cert with a late reset (curl reset, Curl aborted); both need a certificate measurement harness, and the wording should not be guessed without it.
- 2026-12-28: Backlog -> Doing. Criteria at claim: a8e9a2e4 72001f5a b27aeb06 c271975f.
- 2026-12-28: Doing -> Done. CI run 52356499357 passed
