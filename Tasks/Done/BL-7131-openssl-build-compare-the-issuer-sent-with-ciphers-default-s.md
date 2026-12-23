---
id: BL-7131
title: OpenSSL build: compare the issuer sent with --ciphers DEFAULT@SECLEVEL=1 with curl
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateIssuerTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7131 — OpenSSL build: compare the issuer sent with --ciphers DEFAULT@SECLEVEL=1 with curl

## Goal

With `--ciphers DEFAULT@SECLEVEL=1` the OpenSSL build sends the issuer of a lone `--cert` certificate when, and only when, curl 8.24.0 does.

## Context

Found while measuring BL-7118 on Linux. The client certificate `u1024` has a 1024-bit issuer, `--cacert` lists that issuer, and the server is
`openssl s_server -verify 5`. With `--ciphers DEFAULT@SECLEVEL=1` curl 8.24.0 (OpenSSL 4.1.1) sent the client certificate alone; Curl sent the issuer too.
Both exit 0. Without `--ciphers` both exit 35 with `ca key too small`. The cause was not looked into, and a 2048-bit issuer at that level was
not tried. See ADR-1735.

## Acceptance criteria

- [x] What curl 8.24.0 sends at `@SECLEVEL=0` and `=1`, with a 1024-bit and a 2048-bit issuer, over TLS 1.2 and 1.3, is recorded in the notes.
- [x] Curl sends the same, pinned by a unit test, or ADR-1735 says why not.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-23 (session lane 2, commit 58833cf218). The reported difference does not reproduce: no product code changed. Certificates curl 8.24.0 (Linux, OpenSSL 4.1.1)
  and Curl sent to `openssl s_server`, the same in both programs and the same over TLS 1.2 and 1.3:

  | `--ciphers` | 2048-bit issuer | 1024-bit issuer |
  |---|---|---|
  | `DEFAULT@SECLEVEL=0`, `=1` | certificate and issuer | certificate and issuer |
  | `DEFAULT@SECLEVEL=2`, `DEFAULT`, `HIGH` | certificate and issuer | exit 35, `ca key too small` |
  | `DEFAULT@SECLEVEL=3` | exit 58, `ee key too small` | exit 58, `ee key too small` |

- The setup of the report was also repeated three times with its own files and with `-verify`, `-Verify` and `-CAfile` on the server: identical. What
  made curl send the certificate alone when BL-7118 was measured was not found.
- `Complete_A1024BitIssuer_IsSentUpToLevelOneAndRefusedOnceTheServerAsksAboveIt` pins levels 0, 1 and 2. The behaviour was right already, so the
  test was seen to fail by leaving the issuer out at levels 0 and 1. ADR-1735 has a sentence on it.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5f3a30b5 f815ffcf c271975f.
- 2026-12-23: Doing -> Done. CI run 51298191849 passed on Windows, Linux and quality; macOS tests are skipped
