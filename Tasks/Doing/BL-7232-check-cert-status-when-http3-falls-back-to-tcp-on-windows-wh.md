---
id: BL-7232
title: Check --cert-status when --http3 falls back to TCP on Windows, where the matching curl refuses a revoked or missing staple
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TlsClientOptionsMapping.cs, Transfer/Engine/Curl.Engine.UnitTests, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-23
completed:
---
# BL-7232 — Check --cert-status when --http3 falls back to TCP on Windows, where the matching curl refuses a revoked or missing staple

## Goal

On Windows, `--http3 --cert-status` that falls back to TCP refuses a revoked or missing staple as curl 8.24.0 does, so blocking UDP cannot switch the check off.

## Context

Over HTTP/3 the Windows build checks the status (ADR-1795); the TCP fallback of the same transfer does not, because `TlsClientOptionsMapping` drops the option for TCP on Windows (ADR-0795).
Over plain TCP without `--http3` that is right: Curl and curl 8.23.0 Schannel answered alike in every case measured. No Schannel curl has HTTP/3, so for `--http3` the matching curl is the official 8.24.0 (LibreSSL).

Measured on 2026-12-23 on Windows against `openssl s_server -status_file` (TCP only, so every `--http3` falls back), a private CA given by `--cacert`, leaf with an OCSP URL that nothing answers:

| Flags besides `--cert-status` | Staple | curl 8.23.0 Schannel | curl 8.24.0 LibreSSL | Curl |
| --- | --- | --- | --- | --- |
| none | revoked / none | 60 / 60 (Schannel revocation) | 91 / 91 | 60 / 60 |
| `--ssl-no-revoke` | revoked / none | 0 / 0 | 91 / 91 | 0 / 0 |
| `--http3 --ssl-no-revoke` | revoked / none | exit 2, no `--http3` | 56 / 56 | **0 / 0** |
| `--http3 --ssl-revoke-best-effort` | revoked / none | exit 2 | 56 / 56 | 56 / **0** |

A good staple was exit 0 everywhere. LibreSSL's stderr: `curl: (56) SSL certificate revocation reason: (UNKNOWN) (-1)` and `curl: (56) No OCSP response received` (note 56, not the 91 it gives without `--http3`; re-measure that, and with `-v`).

## Acceptance criteria

- [ ] On the Schannel build, `--http3 --cert-status` falling back to TCP ends with curl 8.24.0's exit code and message for a revoked and for a missing staple, and 0 for a good one.
- [ ] `--cert-status` over TCP without `--http3` on the Schannel build stays ignored (ADR-0795).
- [ ] Unit tests pin both, and an ADR amends ADR-0795 and ADR-1795.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d04a952f edac58bc 282e402a c271975f.
