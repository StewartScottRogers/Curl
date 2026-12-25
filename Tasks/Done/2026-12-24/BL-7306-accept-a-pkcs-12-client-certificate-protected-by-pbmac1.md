---
id: BL-7306
title: Accept a PKCS#12 client certificate protected by PBMAC1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7306 — Accept a PKCS#12 client certificate protected by PBMAC1

## Goal

On the OpenSSL build a `--cert-type P12` file whose MAC is PBMAC1 (RFC 9579) is used, as curl uses it.

## Context

Measured by session lane 4 on 2026-12-24 with curl 8.24.0 on Linux (`curlimages/curl:8.24.0`, OpenSSL 3.5.10) against `openssl s_server -Verify 3`, TLS 1.2 and 1.3, beside BL-7257 (ADR-1891): exit 0 for a file `openssl pkcs12 -export -pbmac1_pbkdf2` wrote, with an RSA key and with an RSASSA-PSS key. Curl gives exit 58, because the BCL's PKCS#12 loader does not check that MAC. The MAC has to be checked by hand before the contents are used, and a wrong passphrase stays exit 58.

## Acceptance criteria

- [x] Unit tests load a PBMAC1 file with an RSA key and with an RSASSA-PSS key as the OpenSSL build.
- [x] A wrong passphrase and a changed file are refused with curl's exit code and text, measured first.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24, session lane 4. Commit: `feat(tls): BL-7306`. Decision and every measured text: ADR-1912.
- Measured first with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1, more than 80 files, TLS 1.2 and 1.3: both builds agree on every one. A wrong passphrase and a changed file are exit 58, `mac verify failure`.
- Cause: the BCL's PKCS#12 loader does not know PBMAC1. `Pkcs12Pbmac1` now checks it by hand, and the BCL reads the file without its MAC.
- The tests use the six files of RFC 9579 appendix A and one OpenSSL wrote with an RSASSA-PSS key.
- SHA-512/224 and SHA-512/256 inside a PBMAC1 come with BL-7307.
- Not copied: curl refuses a file with an empty passphrase and triple DES (`Documentation/Known-Upstream-Curl-Defects.md`).
- Also changed: a file without a MAC and a wrong passphrase now gives curl's `bad decrypt` text.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c1c63f20 d4612b2e c271975f.
- 2026-12-24: Doing -> Done. CI run 51609233850 passed
