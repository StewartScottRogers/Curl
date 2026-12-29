---
id: BL-7618
title: Say under -v which Windows TLS setting could not be read
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/WindowsTlsPolicy.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7618 — Say under -v which Windows TLS setting could not be read

## Goal

When a Windows TLS setting cannot be read, the diagnostic log names it.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. A SCHANNEL registry value that cannot be read counts as "allows nothing" (ADR-2042). That is the safe choice, but the user sees only `SEC_E_ALGORITHM_MISMATCH` or a narrower offer and cannot find the cause.

## Acceptance criteria

- [ ] Curl's own diagnostic log names the setting and the reason; `-v` stays as curl's output.
- [ ] A unit test pins it with a reader that throws. No registry value of a computer is changed.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: e17a62e5 2c7da3dc c271975f efc6e1b7.
