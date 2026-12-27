---
id: BL-7455
title: Expand --ciphers aliases over every OpenSSL TLS 1.2 suite on the OpenSSL build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherSuites.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherString.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7455 — Expand --ciphers aliases over every OpenSSL TLS 1.2 suite on the OpenSSL build

## Goal

On the OpenSSL build, `--ciphers` aliases such as `ALL`, `HIGH`, `DEFAULT` and `AESCCM` select the same TLS 1.2 suites, in the same order, as curl 8.24.0 on OpenSSL 3.5 does.

## Context

BL-7420 (ADR-0817 amendment) made every suite name work, but the added CCM, ARIA, Camellia, anonymous and NULL suites are selected by name only, so no alias and no `DEFAULT` list holds them. Found by reading the code and `openssl ciphers`; not yet measured against curl.

## Acceptance criteria

- [x] For each alias `openssl ciphers` accepts, the suites Curl offers match those curl 8.24.0 offers, measured from the ClientHello.
- [x] The default ClientHello with no `--ciphers` still matches curl's.
- [x] Focused unit tests in `Curl.Networking.UnitTests` pin them, and the four quality gates hold.

## Notes

- Measured with curl 8.24.0 and OpenSSL 3.5.10 (`curlimages/curl:8.24.0`) from the ClientHello in `--trace`, `--tls-max 1.2`, each alias `openssl ciphers` accepts at `@SECLEVEL=0` and at the default level. The lists are data in `OpenSslCipherStringMeasuredAliasTests`; the default, `DEFAULT`, `HIGH` and `ALL` hellos are pinned in `HandBuiltTlsProviderTests.OfferedSuiteFamilies.cs`, which also asserts no anonymous, NULL or export suite.
- The default and `DEFAULT` hellos already matched (27 suites). `SSLv3` and `TLSv1` were wrong besides the missing suites. ADR-0817 is amended; ADR number 1996 was not used.
- `SUITEB*` aliases take their suites only; the Suite B narrowing of groups and signature schemes is not done.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f891d43d 8348e09f cbbcb88d.
- 2026-12-27: Doing -> Done. CI run 52149492548 passed
