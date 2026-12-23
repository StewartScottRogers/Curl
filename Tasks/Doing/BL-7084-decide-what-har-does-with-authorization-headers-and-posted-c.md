---
id: BL-7084
title: Decide what --har does with Authorization headers and posted credentials
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har]
requirement: none
created: 2026-12-22
completed:
---
# BL-7084 — Decide what --har does with Authorization headers and posted credentials

## Goal

A `--har` file does not hold credentials in clear unless the user asked for that, or the option help says plainly that it does.

## Context

Reported by the lane that fixed BL-6994 (ADR-1689): URLs in HAR files are redacted, but `Authorization` headers and `postData` are still recorded in clear. Check the option help and earlier ADRs first, decide, and record it in an ADR.

## Acceptance criteria

- [ ] Tests pin what is written for `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie` and a form field named `password`.
- [ ] The option help and `--ai-help` say it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fcfaba42 e632e97a c271975f efc6e1b7.
