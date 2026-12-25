---
id: BL-7134
title: Verify RSA-PSS and Ed25519ph signatures by a --sigstore-key key
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/ManagedKey.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/PublicKeySignature.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7134 — Verify RSA-PSS and Ed25519ph signatures by a --sigstore-key key

## Goal

A bundle whose managed key signed with RSA-PSS or Ed25519ph, both in Sigstore's algorithm registry, verifies with `--sigstore-key`.

## Context

Found in BL-7122 (ADR-1772, "Still left out"). `ManagedKey` checks RSA keys with PKCS #1 v1.5 and SHA-256 only, and Ed25519 keys over the signed bytes only, so such a bundle fails with exit 60 as a signature that does not verify. Read: protobuf-specs `sigstore_common.proto` lists `PKIX_RSA_PSS_2048_SHA256`, `_3072_` and `_4096_` and `PKIX_ED25519_PH`; the Rekor v2 `CLIENTS.md` says pure Ed25519 cannot be used for a `hashedrekord` entry, so an Ed25519 key that signs a file directly signs as Ed25519ph (RFC 8032, SHA-512). `Curl.Cryptography`'s `Ed25519` has no Ed25519ph. The task decides how the scheme is chosen: a PEM key does not name it, and the bundle's own word is unauthenticated.

## Acceptance criteria

- [x] Tests accept an RSA-PSS and an Ed25519ph signature by the named key and refuse each over other bytes; Ed25519ph is also checked against RFC 8032 section 7.3.
- [x] The option help and `--ai-help` state the supported signatures.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- The scheme is not chosen from the bundle: an RSA key is tried with PKCS #1 v1.5 and then PSS, an Ed25519 key with Ed25519 and then Ed25519ph; the hash is SHA-256 for RSA and SHA-512 for Ed25519ph. Why that is safe: ADR-1924.
- `Curl.Cryptography` gains `Ed25519.VerifyPrehashed` and, for PSS, a salt of any length (Sigstore's signer uses the longest one).
- Published vectors: RFC 8032 section 7.3 for Ed25519ph, and 97 Wycheproof RSA-PSS vectors (2048 bits, SHA-256, MGF1 with SHA-256), refused ones included.
  Altered signatures, other bytes, other keys and a signature of the other scheme are refused, also through a whole bundle (`ManagedKeyBundleTests`).
- `curl --extended-help sigstore` and `curl --ai-help extensions` name the supported signatures, checked in the built Curl.
- Gates on 2026-12-24: `Curl.Cryptography` and `Curl.Extension.Sigstore` 0 failing members. `dotnet format` is clean on the libraries and the Cryptography tests.
- Tests, Windows: Cryptography 1610, Sigstore 336, Tls 1582, Engine 3717 passed. Linux: Cryptography 1606, Sigstore 336, Tls 1582, Engine 3707 passed. No failures.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 61f85d6a 197d7b3b c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51662325923 passed
