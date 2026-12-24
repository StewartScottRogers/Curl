---
id: BL-7317
title: Read a stapled OCSP response written in BER as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspBasicResponse.cs, Security/Tls/Curl.Tls.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7317 — Read a stapled OCSP response written in BER as curl does

## Goal

A good OCSP response whose wrapping is BER but not DER is judged as curl judges it.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7284 (ADR-1894). `--cert-status` is curl 8.24.0 over TCP and HTTP/3, on Linux (OpenSSL) and Windows (LibreSSL), all alike. Schannel is the stapled revocation check of the curl 8.23.0 Windows carries. `OcspBasicResponse.Read` reads DER only, so Curl takes all three for malformed.

| A good response whose | `--cert-status` | Schannel |
| --- | --- | --- |
| `OCSPResponse` sequence has a four-byte length | good | good |
| `BasicOCSPResponse` sequence has a four-byte length | good | good |
| `response` octet string is constructed, in two parts | good | exit 60, `the revocation status is unknown` |

BER inside the signed `tbsResponseData` was not measured. The signature must go on being checked over the bytes as sent.

## Acceptance criteria

- [ ] Unit tests pin the three rows for `--cert-status` and for the Schannel build's revocation check, re-measured first.
- [ ] A revoked response written each of these ways is reported as curl is measured to report it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c28bd614 92583c69 c271975f.
