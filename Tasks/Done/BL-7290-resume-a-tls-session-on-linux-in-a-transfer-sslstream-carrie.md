---
id: BL-7290
title: Resume a TLS session on Linux in a transfer SslStream carries
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7290 — Resume a TLS session on Linux in a transfer SslStream carries

## Goal

On Linux a second connection of a run resumes the first one's session when `SslStream` carries the transfer, as curl 8.24.0 does.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
Without `-v`, `--cert` or another option that picks the hand-built client: curl resumes the second URL (nginx `reused=r`, `%{num_certs}` 0). Curl makes full handshakes (`reused=.`, `%{num_certs}` 1), before and after BL-7247; no case resumed wrongly.
Not tested, likely cause: .NET on Linux caches a client session only when the options carry no `CipherSuitesPolicy`, and ADR-1802 always sets one. ADR-0140 decides which client carries a transfer; the hand-built one resumes.

## Acceptance criteria

- [x] A plain second GET of one server in one run resumes on Linux, seen by the server and as `%{num_certs}` 0, and never across a peer or setting ADR-1877 tells apart.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Resolved by BL-7274 (ADR-1878): no Linux connection runs on `SslStream` any more. Measured 2026-12-24 with the built Curl, no `-v`, 28 cases against curl
  8.24.0: a plain second GET resumes (`reused=r`, `%{num_certs}` 0) and no case resumes that curl refuses. The rest is known: TLS 1.2 (BL-7291) and
  a changed proxy (deliberate, ADR-1877). The unit test that pins it is `ChooseInBuild_WithAPlainOptionSetInTheOpenSslBuild_IsTheHandBuiltClient`.
  Close it with BL-7274.
- Checked again on 2026-12-24 by the independent review of BL-7274, on Linux against `openssl s_server`: a plain second GET is `Reused` and `%{num_certs}` 0, also
  under `-k`; another port, another name, `-k` added or removed, `--curves`, `--tlsv1.3` and `--cert` each give `New`. The unit test named above passes in a Linux container.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 1805e709 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. Resolved by BL-7274 (5ade7803a3), confirmed by the independent TLS review; CI run 51572743242 passed on a commit that holds it.
