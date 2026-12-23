---
id: BL-7137
title: Check the stapled OCSP response over HTTP/3 for --cert-status
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7137 — Check the stapled OCSP response over HTTP/3 for --cert-status

## Goal

`--cert-status` fails an HTTP/3 transfer whose server staples no good OCSP response, as curl 8.24.0 does.

## Context

Found in BL-7129, measured on 2026-12-23 with the published Curl and curl 8.24.0 on Windows (LibreSSL) and Linux (OpenSSL 4.1.1), against a
server that staples nothing: `--http3-only --cacert root.crt --cert-status`.

- curl exits 91, `curl: (91) Failed to connect to <host>:<port> after N ms: SSL server certificate status verification FAILED`. Under `-v` it
  prints `SSL certificate verified via OpenSSL.` and then `No OCSP response received`. It exits 91 under `-k` too.
- Curl exits 0 and says nothing, so the check the user asked for is silently not made.

Not measured: a staple that is present, good, revoked or malformed.

## Acceptance criteria

- [ ] Over HTTP/3 a server without a staple ends in exit 91 with curl's text under `--cert-status`, with and without `-k`, pinned by unit tests.
- [ ] A good and a revoked staple are measured with curl 8.24.0 and Curl gives the same.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 76baee8b 1f615abd c271975f.
