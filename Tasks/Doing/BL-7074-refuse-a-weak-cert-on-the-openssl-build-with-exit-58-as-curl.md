---
id: BL-7074
title: Refuse a weak --cert on the OpenSSL build with exit 58, as curl does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7074 — Refuse a weak --cert on the OpenSSL build with exit 58, as curl does

## Goal

A client certificate below OpenSSL's security level is refused with curl's exit code and text.

## Context

Left over from BL-6975 (ADR-1684), which did this for server chains. curl 8.24.0 exits 58 (`ee key too small`) for a 1024-bit `--cert`; SHA-1 client certificates still need measuring.

## Acceptance criteria

- [ ] A 1024-bit RSA `--cert` exits 58 with curl's text, a SHA-1 one gives what curl 8.24.0 was measured to give, and `@SECLEVEL=0` accepts both.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c9b7515e c271975f efc6e1b7.
