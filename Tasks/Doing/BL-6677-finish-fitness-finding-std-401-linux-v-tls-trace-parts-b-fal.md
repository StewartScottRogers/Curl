---
id: BL-6677
title: Finish fitness finding STD-401: Linux -v TLS trace parts (b) false verified block on a client-cert handshake failure, (c) ALPN offer and Trust Anchors order around Client hello, (d) TLS 1.3 client CERT verify/Finished, TLS 1.2 stray change cipher spec, close notify and post-handshake alert lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd401PartsBcdTests.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6677 — Finish fitness finding STD-401: Linux -v TLS trace parts (b) false verified block on a client-cert handshake failure, (c) ALPN offer and Trust Anchors order around Client hello, (d) TLS 1.3 client CERT verify/Finished, TLS 1.2 stray change cipher spec, close notify and post-handshake alert lines

## Goal

<!-- One sentence: the observable outcome once this task is done. -->

## Context

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [ ] <!-- A statement someone else can check from the repository without asking a question. -->

## Notes

## Log

- 2026-12-10: Created.

## Context (from BL-6633)

BL-6633 fixed STD-401 part (a): the refused-certificate trace now prints `OpenSSL verify result: <hex>` and the negotiated group and signature (no `[blank] / UNDEF`). Still open from the finding (see BL-6633's Context for the verbatim text, curl 8.23.0): (b) TLS 1.2 server requiring a client cert, none sent, must print only the alert line and `TLS connect error` (no `SSL connection using`, no `Server certificate:` block, no "verified via OpenSSL"; it did not reproduce in unit-level reading of SslStreamTlsProvider.JudgeFailedHandshake, so reproduce with `openssl s_server -Verify 1 -tls1_2` first); (c) `ALPN: curl offers` before `Client hello (1)`, `SSL Trust Anchors:` after it; (d) `(OUT) CERT verify (15)` and `(OUT) Finished (20)` for a TLS 1.3 client cert, no `(IN) TLS change cipher` on TLS 1.2, `(IN) TLS alert, close notify (256)` after the server closes, and TLS 1.3 post-handshake `certificate_required` lines `TLS alert, unknown (628)` and `OpenSSL SSL_read: ...`.
- 2026-12-10: Backlog -> Doing. Criteria at claim: fbecace0.
