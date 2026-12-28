---
id: BL-7420
title: Take every TLS 1.2 cipher suite of curl's OpenSSL by name in --ciphers
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherSuites.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherString.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7420 — Take every TLS 1.2 cipher suite of curl's OpenSSL by name in --ciphers

## Goal

On the OpenSSL build, `--ciphers` takes the name of every TLS 1.2 suite that OpenSSL 3.5.10 has.

## Context

Measured by session lane 6 on 2026-12-26 during BL-7360 with `curlimages/curl:8.24.0` (OpenSSL 3.5.10): each of these connects in curl and is exit 59, `failed setting cipher list: ...`, in Curl.

`--tls-max 1.2 --ciphers <name>:@SECLEVEL=0`, with ECDHE-ECDSA-AES128-CCM, ECDHE-ECDSA-AES128-CCM8, ECDHE-ECDSA-ARIA128-GCM-SHA256, ECDHE-ECDSA-CAMELLIA128-SHA256 and ECDHE-ECDSA-NULL-SHA.

`--tls13-ciphers TLS_AES_128_CCM_8_SHA256 --ciphers DEFAULT:@SECLEVEL=0` connects in curl too, and is exit 35, `no ciphers available`, in Curl.

ADR-0817 left them out because the `TlsCipherSuite` list and `SslStream` lack them. Since ADR-1878 every connection off Windows runs on the hand-built client, whose `Tls12CipherSuite` already has the CCM, ARIA and Camellia ones.

## Acceptance criteria

- [x] Each command above gives what curl 8.24.0 gives on the OpenSSL build, and an amendment of ADR-0817 says which suites are taken.
- [x] The names of the other suites `curl:8.24.0` takes (`openssl ciphers -v ALL:COMPLEMENTOFALL:@SECLEVEL=0` in its image) are checked the same way.
- [x] Focused unit tests in `Curl.Networking.UnitTests` pin them and are platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Taken from the OpenSSL builds themselves: `openssl ciphers -v ALL:COMPLEMENTOFALL:@SECLEVEL=0` (`curlreview/openssl-tls:1`, OpenSSL 3.5.9; curl is `curlimages/curl:8.24.0`, OpenSSL 3.5.10) lists 155 TLS 1.2 names. Against `openssl s_server`, curl connects 89 of them at `@SECLEVEL=0` and is exit 35 `no ciphers available` for the 65 PSK and SRP ones (the other line of the run is the TLS 1.3 CCM_8 command). A Linux build of Curl gives the same exit code and message for every name at `@SECLEVEL=0` (156 rows), with no level and at `@SECLEVEL=1` (89 rows each), and for the TLS 1.3 CCM_8 and PSK-mixed commands (8 rows).
- Anonymous, NULL and CCM_8 suites are offered only at level 0; `TLS_AES_128_CCM_8_SHA256` is now offered there too. ADR-0817 is amended.
- The added names are selected by name only; what `ALL`, `HIGH` and `DEFAULT` expand to is unchanged, so no new ADR number was used.

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9d901ef8 0192537e 63717af6 c271975f.
- 2026-12-27: Doing -> Done. CI run 52115913703 passed
