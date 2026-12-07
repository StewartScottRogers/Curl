---
id: BL-6428
title: Windows --ssl-auto-client-cert chooses the store certificate the server's CertificateRequest names, not just the first qualifying one
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/AutomaticClientCertificate.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6428 — Windows --ssl-auto-client-cert chooses the store certificate the server's CertificateRequest names, not just the first qualifying one

## Goal

With several qualifying certificates in the personal store, --ssl-auto-client-cert offers the one that chains to an authority the server names, as Schannel does.

## Context

BL-6423 filters the single first-qualifying certificate by the server named issuers; a later store certificate that does match is never tried. Start from AutomaticClientCertificate.Choose and SslStreamTlsProvider.ToCertificateSelection.

## Acceptance criteria

- [x] A store holding a non-matching first certificate and a matching second one presents the second, pinned by a unit test in Curl.Networking.UnitTests; quality gates stay at 0 failing members.

## Notes

AutomaticClientCertificate.ChooseAll keeps every qualifying store certificate; the Schannel build with --ssl-auto-client-cert offers, at the handshake, the first one chaining to an authority the server names (FirstAcceptedBy); the connection keeps the offered one and disposes the rest (KeepOfferedOrFirst). Pinned in SslStreamTlsProviderTests.AutoClientCertificateIssuers and AutomaticClientCertificateTests; Curl.Networking.UnitLibrary 0 failing members.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 3a82b137.
- 2026-12-05: Doing -> Done. Schannel auto client cert now tries later store certificates that chain to the server's named issuers
