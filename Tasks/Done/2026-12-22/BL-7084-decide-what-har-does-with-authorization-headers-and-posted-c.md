---
id: BL-7084
title: Decide what --har does with Authorization headers and posted credentials
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CredentialQueryRedactor.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/CredentialQueryRedactorTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7084 — Decide what --har does with Authorization headers and posted credentials

## Goal

A `--har` file does not hold credentials in clear unless the user asked for that, or the option help says plainly that it does.

## Context

Reported by the lane that fixed BL-6994 (ADR-1689): URLs in HAR files are redacted, but `Authorization` headers and `postData` are still recorded in clear. Check the option help and earlier ADRs first, decide, and record it in an ADR.

## Acceptance criteria

- [x] Tests pin what is written for `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie` and a form field named `password`.
- [x] The option help and `--ai-help` say it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in 13f6d9b91c. Decided (ADR-1747): cookie and credential-named header values and credential fields of a form postData are written as REDACTED; other bodies, every response body included, are kept, and the option help and --ai-help extensions say so. No opt-out option. Har unit tests 60 passed 1 skipped, Protocol.Abstractions 2127 passed 14 skipped, Extension.Composition 90 passed, Conformance.Extended 1749 passed 1 skipped; both libraries 0 failing members.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fcfaba42 e632e97a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
