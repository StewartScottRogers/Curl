---
id: BL-6919
title: Fix CI failure job Build and test (ubuntu-latest, macos-latest): TLS routing rows with a client certificate expect SslStream on the OpenSSL build
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/TlsClientRoutingTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs]
requirement: none
created: 2026-12-18
completed:
---
# BL-6919 — Fix CI failure job Build and test (ubuntu-latest, macos-latest): TLS routing rows with a client certificate expect SslStream on the OpenSSL build

## Goal

TlsClientRoutingTests pass on Linux and macOS as well as Windows, each build's routing answer for a client certificate pinned by its own test.

## Context

CI run 50430833174 at 7024a5056d failed Reason_WithAPlainOptionSet_IsNull and Choose_WithAPlainOptionSet_IsSslStream on Linux and macOS for the `ClientCertificate: client.p12` row. BL-6880 (ADR-1661) routes a verified OpenSSL-build connection with --cert to the hand-built client; the Schannel build still uses SslStream. Files: Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs and its tests.

## Acceptance criteria

- [ ] The client-certificate row is out of the plain option sets, and tests pin both builds' Choose answer by injecting the build flag.
- [ ] Curl.Networking.UnitTests fast tests pass and Curl.Networking.UnitLibrary stays inside the quality gates.

## Notes

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 0de08bf4 e3db8979.
