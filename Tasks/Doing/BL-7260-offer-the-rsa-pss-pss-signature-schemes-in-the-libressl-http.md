---
id: BL-7260
title: Offer the rsa_pss_pss signature schemes in the LibreSSL HTTP/3 ClientHello as curl 8.24.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/ClientHelloProfile.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7260 — Offer the rsa_pss_pss signature schemes in the LibreSSL HTTP/3 ClientHello as curl 8.24.0 does

## Goal

On Windows the HTTP/3 ClientHello offers the signature schemes curl 8.24.0 offers, in its order.

## Context

Noted by session lane 3 beside BL-7170: curl 8.24.0's official Windows build (LibreSSL) offers 0x080b, 0x080a and 0x0809 (`rsa_pss_pss_*`); `ClientHelloProfile.LibreSsl`, measured with curl 8.18.0, lists none of them (read in the code). The recorded hello was not kept, so measure it again first, the whole extension with its order.

## Acceptance criteria

- [ ] The `signature_algorithms` list of curl 8.24.0's HTTP/3 ClientHello on Windows is measured again and recorded in this task.
- [ ] `ClientHelloProfile.LibreSsl` offers that list, and `ClientHelloProfileTests` pins it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fd805488 9d0f8c53 c271975f.
