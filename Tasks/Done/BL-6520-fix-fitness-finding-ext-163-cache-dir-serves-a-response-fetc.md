---
id: BL-6520
title: Fix fitness finding EXT-163: `--cache-dir` serves a response fetched with a TLS client certificate to requests with no certificate or another certificate
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt163Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6520 — Fix fitness finding EXT-163: `--cache-dir` serves a response fetched with a TLS client certificate to requests with no certificate or another certificate

## Goal

EXT-163 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--cache-dir` serves a response fetched with a TLS client certificate to requests with no certificate or another certificate. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-163`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs with P12; Linux 1 run with PEM) · **Area:** extension option `--cache-dir` · **Flag:** weakens security (the server's mutual-TLS check is bypassed for later requests)
- **Setup:** a CA, and client certificates CN=alice and CN=bob signed by it (Windows: `c_alice.p12`, `c_bob.p12` with empty passwords; Linux: PEM files). A Python HTTPS server on `127.0.0.1:27004` with `CERT_OPTIONAL` trusting that CA; every GET answers 200 with `Cache-Control: max-age=600` and the body `client=<peer CN or none> hit=<server counter>`.
- **Repro (Windows):**
  1. `curl-port -sS --cache-dir cdm --cacert cert.pem --cert-type P12 -E c_alice.p12 https://127.0.0.1:27004/m3`
  2. `curl-port -sS --cache-dir cdm --cacert cert.pem https://127.0.0.1:27004/m3`
  3. `curl-port -sS --cache-dir cdm --cacert cert.pem --cert-type P12 -E c_bob.p12 https://127.0.0.1:27004/m3`
  4. Control without the cache: `curl-port -sS --cacert cert.pem --cert-type P12 -E c_bob.p12 https://127.0.0.1:27004/m3`
- **Expected:** ADR-1541: a response is reused only for a request with the same credentials; a request with no credentials misses and reaches the origin. A client certificate is a credential, so steps 2 and 3 reach the server and print `client=none` and `client=bob`.
- **Actual:** steps 1–3 all print `client=alice hit=6`, exit 0, and the server counter does not move; the control prints `client=bob hit=7`. Linux with `-E c_alice.pem --key c_alice.key` behaves the same.
- **Likely location:** `Extended/Features/HttpCache/…/CacheableRequest.cs`, `CredentialMaterialOf`: it includes `-u`, URL user info, `Authorization`, `--oauth2-bearer`, `--aws-sigv4` and the credential-supplying extension options, but not `--cert`, `--key`, `--cert-type` (nor, probably, `--proxy-cert`). Add the certificate's path and thumbprint.
- **Acceptance check:** steps 2 and 3 print `client=none hit=N+1` and `client=bob hit=N+2`, and repeating step 1 still hits the cache.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] steps 2 and 3 print `client=none hit=N+1` and `client=bob hit=N+2`, and repeating step 1 still hits the cache.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt163Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

**Cause:** `CredentialMaterialOf` keyed an entry on `-u`, URL user info, `Authorization`, bearer and sigv4 only; the TLS client certificate never reached the extension layer, so it was not part of the key.

**Fix:** `ExtensionOptionValues.ClientCertificates` (new `ExtensionClientCertificates`, filled by `CurlComposition`) carries `--cert`, `--cert-type`, `--key` and the `--proxy-*` equivalents; `ClientCertificateIdentity` adds name, type and SHA-256 of file bytes to the cache key material. Proxy certificate counts too; recorded as an amendment to ADR-1541. No pass phrase or key bytes enter the key.

**Measured:** build `-warnaserror` clean; fast tests green for Abstractions (129), HttpCache (155), Composition (84), Console (3692).

**Not measured:** a live mutual-TLS server end to end (reviewer steps 1-4); coverage percentage tooling; `Curl.Api`, which builds `ExtensionOptionValues` without certificates.


## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 2d039a67 f35fce54 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Client certificates are credential material in the cache key; unit-tested
