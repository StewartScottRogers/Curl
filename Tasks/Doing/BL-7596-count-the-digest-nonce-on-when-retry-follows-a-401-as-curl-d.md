---
id: BL-7596
title: Count the Digest nonce on when --retry follows a 401 as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7596 — Count the Digest nonce on when --retry follows a 401 as curl does

## Goal

A `--retry` that follows a transfer ending with the server's 401 sends the nonce count that curl 8.24.0 sends.

## Context

Found by lane 1 in BL-7591, measured on Windows: Curl answers with `nc=00000001` where curl sends `nc=00000002`, with or without a refused connect in between. The proxy's count already matches. A server that checks the count can take a repeated one for a replay.

## Acceptance criteria

- [ ] curl 8.24.0 is measured for `--digest` and `--anyauth` with `--retry` after a 401, with the same nonce and with a new one in the challenge, and Curl sends the same `Authorization` headers apart from random values.
- [ ] The BL-7518 and BL-7591 cases still match.
- [ ] Unit tests pin the count.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1b186b3a adde70b2 67039723 c271975f efc6e1b7.
