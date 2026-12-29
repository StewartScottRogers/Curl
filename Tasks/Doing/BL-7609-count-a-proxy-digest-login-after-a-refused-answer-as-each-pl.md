---
id: BL-7609
title: Count a proxy Digest login after a refused answer as each platform's curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7609 — Count a proxy Digest login after a refused answer as each platform's curl does

## Goal

After a proxy refuses a Digest answer with a 407 without `stale=true`, Curl uses the nonce and count that the platform's curl 8.24.0 uses.

## Context

Left over from BL-7596, which settled the server login: the Windows (SSPI) build keeps the nonce and counts on, the Linux (OpenSSL) build takes the new nonce and counts from 1 (ADR-2024). For a proxy login Curl keeps the nonce on every platform. That matches curl on Windows; the Linux build's proxy login was not measured.

## Acceptance criteria

- [ ] curl 8.24.0's OpenSSL build on Linux is measured for refused proxy answers, with `--proxy-digest` and `--proxy-anyauth`, for `http` through `-x` and for a CONNECT, and Curl's nonce and count are the same.
- [ ] The Windows sequences of BL-7596 still match.
- [ ] Unit tests pin each platform's answer.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: c7ee7078 84fa382a 944dd7db c271975f efc6e1b7.
