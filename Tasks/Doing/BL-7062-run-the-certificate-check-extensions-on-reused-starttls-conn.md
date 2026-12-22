---
id: BL-7062
title: Run the certificate-check extensions on reused STARTTLS connections and FTPS data connections
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7069]
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingConnector.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7062 — Run the certificate-check extensions on reused STARTTLS connections and FTPS data connections

## Goal

`--mldsa-verify`, `--require-sct` and `--dane` check, or refuse, every TLS connection a transfer uses, including a reused connection upgraded with STARTTLS and an FTPS data connection.

## Context

Found while fixing BL-6982 (ADR-1682), which made these checks run over HTTP/3 and on reused HTTP/2 and HTTP/3 connections. These two routes were left unchecked, so the protection the user asked for is skipped without notice. Reported by the lane from its work there; confirm each route first.

## Acceptance criteria

- [ ] A test shows a reused STARTTLS connection whose chain fails a check ends with exit 60.
- [ ] A test shows an FTPS data connection whose chain fails a check ends with exit 60 (or an ADR states why the control connection's check covers it).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: BL-7069 (4c6fa1272d, ADR-1690) settled the FTPS half: a data connection is checked on its control connection's chain, and a refused one exits 60. Only reused STARTTLS connections are left.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b192ca8e 2b7e776f c271975f efc6e1b7.
