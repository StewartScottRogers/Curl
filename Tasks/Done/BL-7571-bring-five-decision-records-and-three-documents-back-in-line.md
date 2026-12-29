---
id: BL-7571
title: Bring five decision records and three documents back in line with the code
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Planning/Decisions, README.md, Documentation/Product/Requirements.md, Transfer/Core/Curl.Core.UnitLibrary/Internals.md]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7571 — Bring five decision records and three documents back in line with the code

## Goal

Each document the truthfulness auditor named says what the code does now, and each overtaken decision record names the one that replaced it.

## Context

Truthfulness auditor of audit 20261228-151006, findings 4 to 10. Keys:
- `truthfulness:Documentation/Planning/Decisions/ADR-0788-http2-status-line-over-http1-refused-on-every-platform.md:http2-status-line-on-windows:stale-adr`: Windows gives exit 1, not 8, when no h2c upgrade was asked.
- `truthfulness:Documentation/Planning/Decisions/ADR-0378-an-unknown-ech-mode-fails-the-transfer-with-exit-43-as-the-ech-build-does.md:unknown-ech-mode-exit:stale-adr`: ADR-0918 refuses every `--ech` with exit 2; ADR-0327 and ADR-0359 do not name it either.
- `truthfulness:Documentation/Planning/Decisions/ADR-1281-smb-and-smbs-are-served-as-in-the-openssl-reference-build.md:smb-in-curl-protocols:stale-adr`: ADR-1528 made SMB an extension.
- `truthfulness:README.md:original-protocol-list:false-statement`: the list ends in a stray `ADR-1263).` and leaves out tftp, ws and wss.
- `truthfulness:Documentation/Planning/Decisions/ADR-1807-m-ends-a-transfer-whatever-it-is-stuck-in.md:EndingLimit:stale-adr`: the limit is 3 s, not 2 s.
- `truthfulness:Transfer/Core/Curl.Core.UnitLibrary/Internals.md:WaitForAttemptAsync-limit:false-statement`: 3 s, not 2 s.
- `truthfulness:Documentation/Product/Requirements.md:smb-served-as-in-reference-build:false-statement`: SMB is an extension.

## Acceptance criteria

- [x] Each of the seven statements is checked against the code or by running the built curl, then corrected; Notes give what was run.
- [x] Overtaken records carry the status and the number of the record that replaced them, and their rows in the Decisions README agree.
- [x] For ADR-0788, curl 8.24.0 and the Windows build are measured first; if Curl's exit 1 is the wrong answer, Notes say so and the coordinator is told.
- [x] The three documents are searched for the same wrong statement elsewhere, and those are corrected too.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-28 on Windows.

- ADR-0788: Curl is wrong, not the record. Filed as BL-7572 (lane 3, which also has the record and its row). A local server answering `HTTP/2 101` or `HTTP/2 200` to plain http through `Record-CurlExchange.ps1`: curl 8.24.0 official exits 8 with no option, `--http2` and `--http1.1`; the built Curl exits 1 except with `--http2`; System32 curl 8.23.0 (no HTTP2) exits 1.
- ECH (ADR-0378, 0327, 0359): built Curl, `--ech bogus`, `true`, `false` each exit 2.
- SMB (ADR-1281, Requirements.md): built `curl -V` lists no `smb`; with `CURL_EXTENSIONS=0` `smb://` is exit 1; `SmbExtension` is registered in `ExtensionCatalogue.cs`.
- README.md: the built `curl -V` protocol line was the source.
- ADR-1807 and Core Internals.md: `MaxTimeWatchdog.EndingLimit` is 3 s (read in the code).
- Searched Product-Overview.md, Protocols.md, README.md and Internals.md for the same statements; no other was wrong.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 52bc28b8 f512a31f dbca78b4 6c0fec25 efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52438714773 passed
