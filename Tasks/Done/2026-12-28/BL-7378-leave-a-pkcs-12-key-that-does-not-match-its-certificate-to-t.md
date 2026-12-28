---
id: BL-7378
title: Leave a PKCS#12 key that does not match its certificate to the handshake on Linux as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-27
---
# BL-7378 — Leave a PKCS#12 key that does not match its certificate to the handshake on Linux as curl does

## Goal

On Linux a PKCS#12 file whose key does not belong to its certificate, or whose RSA key has wrong parts, gives curl's exit code.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352 with altered files made for the purpose: curl 8.24.0 on Linux goes on to the handshake and gives exit 56, or exit 0 where the wrong part is not used; Curl refuses the file with exit 58 before connecting.

## Acceptance criteria

- [x] A unit test pins what happens for a key of another certificate and for an RSA key with a wrong part, once each is measured again.
- [x] The built Curl gives curl's exit code for each on Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(networking): BL-7378`, ADR-1974. Measured again with curl 8.24.0 on Linux: a key of another certificate is exit 58, with or without a shared `localKeyID` (Curl gave 56 with one; fixed); one wrong `d`, `dP`, `dQ` or `qInv` is exit 0 (fixed, `Pkcs12RsaKeyParts`). Finished 2026-12-27 by session lane 4: a key whose `d` and CRT parts are all wrong is loaded and signs what the server refuses (`SpoiledSignatureTlsSigningKey`; exit 56 under TLS 1.3, 35 under TLS 1.2). On Linux the built Curl and curl 8.24.0 give the same codes: all parts wrong 56 and 35, one wrong `d` 0, another certificate's key 58.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: e760fb4d a81bde83 c271975f.
- 2026-12-26: Doing -> Backlog. Session lane 2 fixed all but the all-parts-wrong key (curl 56, Curl 58); see Notes
- 2026-12-27: Backlog -> Doing. Criteria at claim: e760fb4d a81bde83 c271975f.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
