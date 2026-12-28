---
id: BL-7323
title: Refuse over HTTP/3 on Windows a self-signed certificate in the Windows stores as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-28
---
# BL-7323 — Refuse over HTTP/3 on Windows a self-signed certificate in the Windows stores as curl 8.24.0 does

## Goal

Over HTTP/3 on Windows a server certificate that is itself the trusted root ends as in curl 8.24.0.

## Context

Seen by session lane 3 on 2026-12-24 during BL-7276 on Windows with `--http3-only`, with and without `--ca-native`: a local server presented the self-signed .NET development certificate, which this computer's Windows stores trust (`CN=localhost`, not a CA). curl 8.24.0 (LibreSSL) exits 60 and Curl 0. Not measured: why LibreSSL refuses it (that it is no CA certificate is a guess), the same certificate named by `--cacert`, and a self-signed one that is a CA. Over TCP the Schannel build is the reference and is not affected.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows over HTTP/3 for a self-signed server certificate, CA and not, trusted through the Windows stores where one is there already and through `--cacert`, and an ADR names the cases.
- [x] Curl gives the same exit codes, pinned by unit tests, or the ADR records why a difference stays.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-26, session lane 3: still not started in the code; put off because the syslog tasks go first. The draft (`test.diff`, `win23.ps1`) is on GitHub in the branch `lane-work/lane-3` under `handoff/lane-3/bl7323`. It cites ADR-1899; use a free number.
- Measured again on 2026-12-26 for a self-signed certificate in no store, with the development certificate's extensions: exit 60, `Failed to connect to localhost:<port> after N ms: SSL peer certificate or SSH remote key was not OK`, `%{ssl_verify_result}` 1, as the draft gives.

- Not started in the code. A draft that has not been compiled, with the failing unit test, the fix and the text of ADR-1899 (a number kept for this task), is on the lanes' computer in
  `%LOCALAPPDATA%\Temp\claude\s\931952836890\scratchpad\lane3b\keep7323`: `test.diff`, and `win23.ps1`, which makes the whole change. A temporary folder can be cleared; what was learned is here.
- Measured on 2026-12-24 on Windows with curl 8.24.0 (LibreSSL 4.4.1) and `--http3-only`, against servers on the same computer whose self-signed certificate for `localhost` was in no Windows store. Every kind ended with exit 60
  without an option and with exit 0 when `--cacert` named it, with or without `--ca-native`: a CA that may sign certificates or has no key usage, a CA whose key usage lacks certificate signing, a certificate that is no CA with no key
  usage, one with the .NET development certificate's extensions, and a CA for client authentication only. So LibreSSL does not mind a self-signed server certificate.
- Read in curl's source (`ossl_win_load_store` in `lib/vtls/openssl.c`): it copies the certificates of the Windows `ROOT` and `CA` stores and leaves out each whose key usage is present without certificate signing. The development
  certificate's holds digital signature and key encipherment only, which explains its exit 60.
- Not measured, because no store may be changed: a self-signed certificate in a Windows store that curl does import.
- The draft's rule: over QUIC on the Windows build, refuse with exit 60 a chain whose root has a key usage without certificate signing, unless `--cacert` or `--capath` leads to it. TCP is not changed.
- Commits aa16a6a090 and a120838de9.
- 2026-12-28: applied lane 3's draft, under ADR-2022 (not 1899). The draft's test certificate had no subject alternative name, so its `--ca-native` rows passed or failed on the name; fixed.
- Measured with curl 8.24.0 against a loopback HTTP/3 server presenting the .NET development certificate already in the Windows stores (opened read only; no store changed): exit 60, `%{ssl_verify_result}` 1, with no option and with `--ca-native`; exit 0 with `--cacert` naming it, with and without `--ca-native`. curl takes over 20 s to load the stores on this computer, so use a long `-m`.
- The CA cases are the `--cacert` and no-store measurements below: the stores hold no self-signed CA certificate whose key a server here could use.
- The built Windows `curl.exe` now gives the same five exit codes against that server.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 40a139c8 ffe7d0a7 c271975f.
- 2026-12-24: Doing -> Backlog. Put back so that BL-7361, an upload that never ends, is done first. Measurements and the draft are in Notes.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 40a139c8 ffe7d0a7 c271975f.
- 2026-12-28: Doing -> Done. CI run 52287684612 passed
