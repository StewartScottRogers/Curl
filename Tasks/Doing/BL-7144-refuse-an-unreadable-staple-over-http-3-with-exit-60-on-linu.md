---
id: BL-7144
title: Refuse an unreadable staple over HTTP/3 with exit 60 on Linux and match curl for a staple not asked for
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7144 — Refuse an unreadable staple over HTTP/3 with exit 60 on Linux and match curl for a staple not asked for

## Goal

An unreadable stapled OCSP response, and a staple the client did not ask for, end over HTTP/3 as they do in curl 8.24.0.

## Context

Found in BL-7137, measured on 2026-12-23 with `--http3-only` against a server that staples each response.

- A response that is not DER, with `--cert-status`: curl on Linux (OpenSSL 4.1.1) refuses it in the handshake with exit 60, Curl gives exit 91. On
  Windows (LibreSSL) both give 91 `Invalid OCSP response`.
- A staple sent without `--cert-status`: Curl exits 35 `The QUIC TLS handshake failed with alert UnsupportedExtension.` on both platforms. curl on
  Windows exits 0, curl on Linux exits 60.

Not measured: either case over TCP.

## Acceptance criteria

- [ ] The unreadable response is exit 60 with curl's text on the OpenSSL build and stays exit 91 on the Windows build, pinned by unit tests.
- [ ] A staple that was not asked for ends as curl 8.24.0 ends it on each build, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 8c2b1c04 e0d58a8b c271975f.
