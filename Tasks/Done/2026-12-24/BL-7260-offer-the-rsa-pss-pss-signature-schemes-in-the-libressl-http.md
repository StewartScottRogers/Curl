---
id: BL-7260
title: Offer the rsa_pss_pss signature schemes in the LibreSSL HTTP/3 ClientHello as curl 8.24.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/ClientHelloProfile.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7260 — Offer the rsa_pss_pss signature schemes in the LibreSSL HTTP/3 ClientHello as curl 8.24.0 does

## Goal

On Windows the HTTP/3 ClientHello offers the signature schemes curl 8.24.0 offers, in its order.

## Context

Noted by session lane 3 beside BL-7170: curl 8.24.0's official Windows build (LibreSSL) offers 0x080b, 0x080a and 0x0809 (`rsa_pss_pss_*`); `ClientHelloProfile.LibreSsl`, measured with curl 8.18.0, lists none of them (read in the code). The recorded hello was not kept, so measure it again first, the whole extension with its order.

## Acceptance criteria

- [x] The `signature_algorithms` list of curl 8.24.0's HTTP/3 ClientHello on Windows is measured again and recorded in this task.
- [x] `ClientHelloProfile.LibreSsl` offers that list, and `ClientHelloProfileTests` pins it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24, session lane 4. Commit: `fix(tls): BL-7260`. No new decision; ADR-0144's ClientHello paragraph is amended.
- Measured with curl 8.24.0's official Windows build (LibreSSL 4.4.1, ngtcp2 1.26.0) and `--http3-only` against a QUIC server on the same computer, five hellos, with and without `--cert-status`. The `signature_algorithms` data is the same in all: `00180806080b060106030805080a050105030804080904010403`, which is `0806 080b 0601 0603 0805 080a 0501 0503 0804 0809 0401 0403`.
- Cause: the list came from curl 8.18.0 (LibreSSL 4.2.1), and `QuicClientSettings` held a second copy of it. It now takes the profile's.
- Curl on Windows now sends the same bytes (read by the same server). It opens nginx over HTTP/3 with an RSASSA-PSS server key, as curl does.
- `ClientHelloProfileTests`, `QuicClientSettingsTests` and the HTTP/3 dial test pin the list; the three failed before the fix. The pinned first Initial of Curl.Quic changed with the hello, so its hash is new.
- Gates: no changed member fails.
- Seen in the same hellos and left for BL-7322: curl also offers X25519MLKEM768 with a key share.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fd805488 9d0f8c53 c271975f.
- 2026-12-24: Doing -> Done. CI run 51581225937 passed
