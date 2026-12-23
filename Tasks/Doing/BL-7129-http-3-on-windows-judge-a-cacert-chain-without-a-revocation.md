---
id: BL-7129
title: HTTP/3 on Windows: judge a --cacert chain without a revocation check, and word a rejected certificate as curl does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7129 — HTTP/3 on Windows: judge a --cacert chain without a revocation check, and word a rejected certificate as curl does

## Goal

Over HTTP/3 a server certificate is accepted or rejected, and the rejection worded, as curl 8.24.0 does it.

## Context

Found while measuring BL-7118 and BL-7119, against a .NET `QuicListener` whose certificate a private root signed.

- **Windows, `--http3-only --cacert root.crt`:** curl.se's 8.24.0 (LibreSSL for QUIC) completes the handshake. Curl exits 60 with
  `schannel: the revocation status is unknown`, and completes it with `--ssl-no-revoke`. `QuicDialer` judges the chain as the Schannel
  build does over TCP (ADR-0321), but no Schannel is in curl's QUIC path.
- **A rejected certificate, Windows and Linux:** curl prints no reason, only `QUIC connect to ... failed: SSL peer certificate or SSH remote key was
  not OK`, and its error is `curl: (60) Failed to connect to <host>:<port> after N ms: SSL peer certificate or SSH remote key was not OK`.
  Curl prints the TCP path's reason and gives that as the error. Measured for an unknown issuer only; a wrong host name, an expired
  certificate and `--cert-status` were not. A `--pinnedpubkey` mismatch does print a reason in curl.

ADR-0144 records the older wording.

## Acceptance criteria

- [ ] On Windows `--http3-only --cacert` accepts a server certificate from a private root with no revocation endpoint, pinned by a unit test.
- [ ] The text for an unknown issuer, a wrong host name and an expired certificate is measured with curl 8.24.0 on Windows and Linux, and Curl's is the same or an ADR says why not.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 255039a0 db164f78 c271975f.
