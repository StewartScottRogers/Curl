---
id: BL-7282
title: Match curl for a staple not asked for or undecodable over TCP and for other TLS failures over HTTP/3
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7282 — Match curl for a staple not asked for or undecodable over TCP and for other TLS failures over HTTP/3

## Goal

A staple that was not asked for or cannot be decoded ends over TCP, and other TLS failures end over HTTP/3, as in curl 8.24.0.

## Context

Left unmeasured by BL-7144 (ADR-1868), which settled the staples over HTTP/3 only. Over TCP nothing was compared. Over HTTP/3 any other TLS failure Curl detects itself, such as another extension the server sends unasked, is exit 35 `The QUIC TLS handshake failed with alert ...`, a text curl does not have; both staple cases ended in exit 60 `SSL peer certificate or SSH remote key was not OK` with OpenSSL, so others may too.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows and Linux for both staples over TCP and for at least three other TLS failures over HTTP/3, and an ADR names the cases.
- [x] Curl gives the same exit codes and messages, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed by commit b971f0adf7; decision and every measured case in ADR-1895. Cause: `QuicHandshakeFailures` gave every TLS failure but a
  refused certificate exit 35 with a text curl does not have, and refused transport parameters exit 7. curl gives 60 and 56, without a reason.
- Extensions the TLS library does not know are now passed over, and those it knows are refused in EncryptedExtensions or beside a certificate
  where RFC 8446 does not specify them, offered or not. 67 types were sent: on Linux Curl now refuses exactly the types curl does.
- Over TCP off Windows an unasked, empty or undecodable staple is exit 35 with OpenSSL's text, as in curl. Windows TCP accepts all, as before.
- A staple Windows did not ask for over HTTP/3 is still passed over, but must be framed as one, as LibreSSL requires.
- A server that chooses no ALPN protocol: curl connects, Curl refuses it (RFC 9001 section 8.1), listed in Known-Upstream-Curl-Defects.md.
- A staple in BER indefinite length is exit 91 in both with another text; trailing bytes are BL-7284. Not measured: TLS 1.2 over TCP, macOS.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 8ae854cd dff6ca0f c271975f.
- 2026-12-24: Doing -> Done. CI run 51572743242 passed
