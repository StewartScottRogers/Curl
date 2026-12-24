---
id: BL-7265
title: Add the missing final newline to AltSvcCurl8240Tests.cs
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitTests/AltSvc/AltSvcCurl8240Tests.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7265 — Add the missing final newline to AltSvcCurl8240Tests.cs

## Goal

`dotnet format Transfer/Core/Curl.Core.UnitTests --verify-no-changes` is clean for that file.

<!-- One sentence: the observable outcome once this task is done. -->

## Context

Measured on 2026-12-23: the command reported `FINALNEWLINE` at line 115 of that file.

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [ ] The command above reports nothing for the file.

- [ ] <!-- A statement someone else can check from the repository without asking a question. -->

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 26075d80 fbecace0.
