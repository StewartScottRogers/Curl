---
id: BL-7063
title: Stop Curl.Api from refusing a resumed TLS session under the certificate-check extensions
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api.UnitLibrary]
requirement: none
created: 2026-12-22
completed:
---
# BL-7063 — Stop Curl.Api from refusing a resumed TLS session under the certificate-check extensions

## Goal

A transfer through `Curl.Api` that asks for a certificate-check extension is not refused merely because its TLS session was resumed and so carried no certificate chain.

## Context

Found while fixing BL-6982 (ADR-1682): every TLS connect is now checked, even with an empty chain, and the console turns session resumption off where that matters. `Curl.Api` keeps resumption on, so a valid server may be refused on its second connection. Read from the code, not reproduced: confirm it first. Narrow `touches` once the place is known.

## Acceptance criteria

- [ ] A test makes two connections with a check on and resumption possible, and both pass for a valid chain and both fail for an invalid one.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: db664686 c271975f efc6e1b7.
