---
id: BL-7528
title: Match how curl refuses odd proxy text and -U with a NUL byte
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TransferProxySelection.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.Setup.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7528 — Match how curl refuses odd proxy text and -U with a NUL byte

## Goal

A proxy or proxy user curl 8.24.0 refuses is refused with its words, its exit code and at its moment.

## Context

Found by session lane 3 on 2026-12-28 during BL-7502, all measured with curl 8.24.0 on Windows and Linux.

- `-x 'http://a b'`: curl says `Bad hostname`, Curl `Malformed input to a URL function`.
- `-x 'http://a%00@h:1'`: curl ends with exit 3; Curl does not.
- `-v` with a proxy variable whose value is refused: curl first writes `* Uses proxy env variable http_proxy == '...'`; Curl does not.
- `-U a%00:b` with a URL that does not parse: curl refuses `-U` first, exit 3 without a retry; Curl reads the URL first and retries it under `--retry-all-errors`.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-28, session lane 6: the first point (`Bad hostname`) and the third (the variable's line before a refusal) were done by BL-7407. The second (`a%00@` in the proxy) and the fourth (`-U` with a NUL byte) remain.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
