---
id: BL-7601
title: Give the Windows TLS settings decision its own number and match two Schannel failure texts
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Planning/Decisions, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7601 — Give the Windows TLS settings decision its own number and match two Schannel failure texts

## Goal

Each decision has one number, and two Schannel failure texts are curl 8.24.0's.

## Context

1. BL-7587 and BL-7590 were written at the same time and both used ADR-2037. The proxy header count decision was pushed first and keeps it; the Windows TLS settings decision becomes ADR-2042.
2. Found by lane 6 in BL-7590: the `SslStream` path writes the aborted-receive line twice under `-v`.
3. Found there too: with `-k` over TLS 1.2 and no certificate, against a .NET server that refuses, Curl says `SEC_E_DECRYPT_FAILURE`; curl 8.24.0 said `Recv failure: Connection was aborted` in 25 of 25 runs. BL-7389's note says otherwise.

## Acceptance criteria

- [ ] `ADR-2042` holds the Windows TLS settings decision; every reference in code, tests, documents, the index and BL-7590's file that means it says 2042, and those that mean the proxy header count still say 2037.
- [ ] Points 2 and 3 are measured with curl 8.24.0's Schannel build, several runs each, and Curl writes the same lines and exit code; BL-7389's case is measured again, and the difference is explained in Notes.
- [ ] Unit tests pin both texts on Windows.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: bd772de3 35b00b01 72016744 c271975f efc6e1b7.
