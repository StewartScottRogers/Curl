---
id: BL-7386
title: Use a --key encrypted under DES in CFB mode over HTTP/3 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/Pbes2Cipher.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7386 — Use a --key encrypted under DES in CFB mode over HTTP/3 on Windows

## Goal

The Windows build uses an RSA or EC `--key` under DES in CFB mode over HTTP/3, as curl does with LibreSSL.

## Context

Measured by session lane 4 on 2026-12-25 beside BL-7331 (ADR-1934), with keys OpenSSL 3.5.9 wrote (`openssl pkcs8 -topk8 -v2 des-cfb`): curl 8.24.0 for Windows uses them, and Curl gives exit 43 over HTTP/3. curl on Linux refuses them, as Curl does. A PKCS#12 file under that cipher was not measured.

## Acceptance criteria

- [x] curl 8.24.0 for Windows is measured with a PKCS#12 file under DES in CFB mode, and the other modes LibreSSL has of the legacy ciphers.
- [x] Unit tests load such a key where LibreSSL is matched and refuse it where OpenSSL is.
- [x] The built Curl uses it over HTTP/3 on Windows.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Lane 2, 2026-12-26. curl 8.24.0 for Windows over HTTP/3 loads RSA and EC keys, as PKCS#8 files and in PKCS#12 key bags or
  certificate safes, under DES in ECB, CBC, OFB and CFB; DES is the only legacy cipher LibreSSL gives other-mode OIDs. Cause:
  `Pbes2Cipher` listed DES-CBC alone. Added ECB, OFB and CFB to the legacy ciphers. Over TCP (Schannel) nothing changes.

- Gates, 2026-12-27: `Measure-CodeQuality.ps1` on Networking and Cryptography over all consuming tests found one member, `LoadAsOpenSslBuild` at complexity 12, everything else 100%; split in "keep LoadAsOpenSslBuild inside the complexity gate", and re-measured with Networking's tests, it no longer fails.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 1eac3484 35346712 8f1ccf10 c271975f.
- 2026-12-27: Doing -> Done. CI run 52074121370 passed
