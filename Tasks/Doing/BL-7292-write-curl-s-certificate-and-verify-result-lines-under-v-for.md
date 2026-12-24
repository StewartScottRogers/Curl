---
id: BL-7292
title: Write curl's certificate and verify-result lines under -v for a resumed TLS session
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7292 — Write curl's certificate and verify-result lines under -v for a resumed TLS session

## Goal

Under `-v` a resumed connection prints the lines curl 8.24.0 prints for it.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
`curl -v --cacert root.pem URL URL`, second connection, TLS 1.3 resumed by both. curl prints and Curl does not: `* SSL verify result: 0` after `SSL reusing session`; `* ALPN: deferred handshake for early data using 'http/1.1'.` with `--tls-earlydata`; and after the ALPN line the whole `* Server certificate:` block, `* OpenSSL verify result: 0` and `* SSL certificate verified via OpenSSL.`, taken from the certificate the session holds. With early data curl writes `ALPN: server confirmed to use 'http/1.1'` where Curl writes `ALPN: server accepted http/1.1`, and `SSL sending N bytes of early data` after the ClientHello rather than before it. `%{num_certs}` 0, empty `%{certs}` and `%{ssl_verify_result}` 0 already match.
Before BL-7247 only an `--ssl-sessions` run showed this; now any second connection of a run does. `TlsSessionRecord.PeerCertificate` holds the certificate. The verify result under `-k` (20 for an unknown issuer) is not held in the record; what curl prints for it on a resumed connection is not measured.

## Acceptance criteria

- [ ] `curl -v` over a resumed connection prints the same lines as curl 8.24.0, with and without `--tls-earlydata`, and under `-k`.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 71d502ee 47f88e4b c271975f.
