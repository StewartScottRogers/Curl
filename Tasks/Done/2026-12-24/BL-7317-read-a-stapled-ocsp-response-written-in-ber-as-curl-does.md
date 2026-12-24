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
completed: 2026-12-24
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

- [x] Unit tests pin the three rows for `--cert-status` and for the Schannel build's revocation check, re-measured first.
- [x] A revoked response written each of these ways is reported as curl is measured to report it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: `OcspBasicResponse.Read` read DER only. Fixed in the commit `fix(tls): BL-7317`, ADR-1913.
- Re-measured with 98 stapled responses, good, revoked and forged, on curl 8.24.0 (OpenSSL 3.5.10 and 4.1.1, LibreSSL) and Schannel 8.23.0; the table is in ADR-1913. BER inside the signed data was measured too: `--cert-status` checks the signature over its DER form, not the bytes as sent as Context says, and Schannel does the reverse.
- The built Curl gives curl's exit code and status for all of them, on Linux over TCP and HTTP/3 and on Windows over HTTP/3 and the Schannel check, but for the two rows ADR-1913 decides: a responder name that is not DER, and a string in parts inside the signed data (LibreSSL refuses that one too).
- `OcspBerResponseTests`: 25 of its 29 cases failed before the fix. Curl.Tls 1576 passed on Windows and Linux, Engine 3717 and 3707. Every member changed is inside the gates; three older ones in the ClientHello code are not (`Tls13ClientHelloBuilder.BuildSessionTicket`, `ClientHelloProfile.Tls12ExtensionOrder`, `Tls12ClientHelloBuilder.InOrder`).

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c28bd614 92583c69 c271975f.
- 2026-12-24: Doing -> Done. CI run 51632217849 passed
