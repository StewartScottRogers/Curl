---
id: BL-7694
title: Refuse an unanchored chain with exit 60 on macOS when the server ends the handshake with an alert
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-31
completed:
---
# BL-7694 — Refuse an unanchored chain with exit 60 on macOS when the server ends the handshake with an alert

## Goal

On macOS, a chain that cannot be anchored is refused with exit 60 and verify result 20, even when the server ends the handshake with an alert.

## Context

CI run 53100198936: ClientCertificateAlertVerifyResultTests, the unanchored-chain case, ends on macOS with exit 35, "TLS connect error: SSL protocol error",
and verify result 1. curl's OpenSSL build gives exit 60 and 20 (measured for STD-471, BL-6880). The test is excluded on macOS until this is done.
Likely cause, not confirmed: Apple's TLS gives Curl no server certificate before the handshake fails.

## Acceptance criteria

- [ ] The test passes on macOS in CI with its macOS exclusion removed.
## Notes

## Log

- 2026-12-31: Created.
