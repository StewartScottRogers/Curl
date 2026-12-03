---
id: BL-6251
title: Windows: -k --ssl-auto-client-cert against a server that refuses the certificate prints the SEC_E_ILLEGAL_MESSAGE read text, as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Curl.Networking.UnitTests/TlsAutoClientCertificateInsecureRefusalTextTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6251 — Windows: -k --ssl-auto-client-cert against a server that refuses the certificate prints the SEC_E_ILLEGAL_MESSAGE read text, as curl 8.23.0 does

## Goal

On Windows, `curl -k --ssl-auto-client-cert` against a TLS 1.3 server that refuses the certificate
Curl presents prints the same text curl 8.23.0 (Schannel) prints, with exit 56.

## Context

This is a follow-up to BL-6213 (fitness finding STD-253, commit range ending `30308dc5dd`).
BL-6213 measured curl 8.23.0 (Git for Windows,
`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1.2\ucrt64\bin\curl.exe`) against WSL
`openssl s_server -tls1_3 -Verify 1`.

- **When the server certificate is verified,** curl prints `curl: (56) Recv failure: Connection
  was aborted`.
- **With `-k`,** curl prints the `SEC_E_ILLEGAL_MESSAGE` read text that STD-192 pinned.

BL-6213 picks the text with a `peerVerified` flag in `TlsFailureMessages.cs`. That flag is true
unless `--insecure`.

The gap is in one case: `-k --ssl-auto-client-cert`, where a server refuses the certificate Curl
presents. Curl prints the aborted text there, while 8.23.0 prints the `SEC_E_ILLEGAL_MESSAGE` text.
BL-6213's Notes have the exact commands. The likely cause is that the auto-client-certificate
path reaches the aborted text by a route other than the `peerVerified` flag.

## Acceptance criteria

- [x] On Windows, re-measure curl 8.23.0 for `-k --ssl-auto-client-cert` against a TLS 1.3 server that requires a client certificate and refuses the one presented, and record the text in Notes.
- [x] `TlsAutoClientCertificateInsecureRefusalTextTests` pins that text, with exit 56, and the BL-6213 tests in `TlsClientCertificateRequiredReceiveTextTests` still pass.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Networking.UnitTests`.

## Notes

- Measured on Windows with curl 8.23.0 Schannel (Git for Windows reference) against WSL `openssl s_server -tls1_3 -Verify 1 -verify_return_error -www` (server certificate and client-CA file generated for the run, `-CAfile` a certificate no client certificate chains to, and a variant with `-attime` in 2125): `curl -k --ssl-auto-client-cert` prints `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received ...`, exit 56, three runs out of three; `-k` alone prints the same text. Curl printed `curl: (56) Recv failure: Connection was aborted` for `-k --ssl-auto-client-cert`: it presented a store certificate (the server's log shows `certificate verify failed`), which routed the socket abort past the refusal mapping, because the mapping applied only when no certificate was presented.
- Not measurable here: the reference's own refusal of a certificate it presented. The user store holds no certificate with the client-authentication usage, so 8.23.0 presented none (the server log reads `peer did not return a certificate`), and an explicit `--cert` PKCS#12 made the reference exit 35 with SEC_E_INTERNAL_ERROR. No certificate was installed in the store, as the task rules require; the presented-certificate case is pinned from the finding's measurement (BL-6213 Notes), which says 8.23.0 prints the SEC_E_ILLEGAL_MESSAGE text.
- Fix: `TlsFailureMessages.AlertReadFailure` treats a Schannel read cut by a socket abort or reset after the server requested a client certificate as the refusal when no certificate was presented or when the peer is not verified (`-k`). With the peer verified the text is still `Recv failure: Connection was aborted` (BL-6213, unchanged). `Std192ClientCertificateRefusalTests.AlertReadFailure_SchannelPeerVerifiedCertificateWasPresented_IsNull` now names the verified case it pins.
- After the fix, Curl.Console against the same server prints the reference's text with exit 56.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` 0 failing members.
- Tests: `TlsAutoClientCertificateInsecureRefusalTextTests` (3 cases, 4 runs) and the BL-6213 `TlsClientCertificateRequiredReceiveTextTests` pass; `Curl.Networking.UnitTests` fast tests: 5228 passed, 33 skipped, 0 failed; whole-solution `dotnet build` 0 warnings, 0 errors.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 2fb90dda faccbe1f 4e7a4037.
- 2026-12-03: Doing -> Done. Insecure auto-client-cert refusal text fixed and pinned; tests and quality pass
