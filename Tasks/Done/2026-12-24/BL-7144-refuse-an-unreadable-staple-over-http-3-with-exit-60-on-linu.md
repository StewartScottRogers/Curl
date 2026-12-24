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
completed: 2026-12-24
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

- [x] The unreadable response is exit 60 with curl's text on the OpenSSL build and stays exit 91 on the Windows build, pinned by unit tests.
- [x] A staple that was not asked for ends as curl 8.24.0 ends it on each build, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit `2e97810a59`. Decision and measurements: ADR-1868 (amends ADR-1795). Cause: the handshake refused any extension it had not offered, a staple included, as exit
  35, and `--cert-status` judged an unreadable response only once the handshake was over.
- curl 8.24.0 was measured on both platforms with eleven staples, each with and without `--cert-status` and `-k`, against a server on this computer built from the
  repository's in-memory QUIC server.
- Compared with the built curl in those 44 cases (before the last rebase, which brought BL-7130 into `QuicDialer`): on Windows and on Linux 43 have the same exit code and the same verify, status and failure lines of `-v`. The one that
  differs is a good response with two bytes after it under `--cert-status`: curl accepts it, Curl gives 91 as before (BL-7284).
- Failing first: 7 of the 13 new TLS tests and the 3 Windows-build connect tests failed without the handshake change. The five OpenSSL-build connect tests were not run
  without it: the filter used missed their display names.
- Results: Tls 1,454 passed, Quic 547, Networking 6,706 (38 skipped), Networking.IntegrationTests 19 (2 skipped), Engine 3,695, Console 3,982, Conformance 4,712,
  DnsQuery 313, WebTransport 113, EncryptedDns 151; format clean; every member changed inside the gates. The gate run lists 8 Networking members, none changed here.
- Not done: either staple over TCP, and other TLS failures over HTTP/3 (BL-7282). The whole solution was not built.
- Seen while comparing BL-7146: `-v` repeats the `Failed to connect to` line for each address (BL-7283).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 8c2b1c04 e0d58a8b c271975f.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
