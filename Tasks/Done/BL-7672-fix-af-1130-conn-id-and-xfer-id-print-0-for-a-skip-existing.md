---
id: BL-7672
title: Fix AF-1130: %{conn_id} and %{xfer_id} print 0 for a --skip-existing transfer where curl prints -1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7672 — Fix AF-1130: %{conn_id} and %{xfer_id} print 0 for a --skip-existing transfer where curl prints -1

## Goal

The defect the audit office reported as AF-1130 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1130 (Low, conformance auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:384`

Location: `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:384`

References: curl 8.22.0 Schannel and curl 8.24.0 LibreSSL, same result. With --skip-existing and an existing -o file, -w '%{conn_id} %{xfer_id}' prints '-1 -1' in curl and '0 0' in Curl. The skipped transfer also uses up a number: against 8.24.0 the next URL in the same run printed '0 0' in curl and '1 1' in Curl. Cause, from reading: SkipExistingOutputFileAsync returns TransferResult.Success(0), and UsedAConnection treats any result not refused before connecting as having used a connection. Phase 2: no ADR found that explains it; ADR-0060 gives conn_id -1 for a URL rejected before connecting.

Reproduction, from the finding:

Run from the repository root:

```powershell
Set-Content $env:TEMP\cf7-exists.txt x; foreach ($c in 'C:\Program Files\Git\ucrt64\bin\curl.exe', (Resolve-Path 'Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe').Path) { & $c -sS --skip-existing -o $env:TEMP\cf7-exists.txt -w '%{conn_id} %{xfer_id}' http://127.0.0.1:18999/ }
```

- Expected: -1 -1
- Actual: 0 0

The finding closes only when a later re-audit by the conformance auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Commits "fix(console,engine): BL-7672 BL-7673 ..." and its complexity refactor. Cause: a transfer skipped by --skip-existing took a connection and transfer number. Serial runs now print -1 -1 and the next transfer 0 0. Under -Z the next transfer is still numbered 1: filed as BL-7682. Test: CurlCommandRunnerSkipExistingTests.cs. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52884266074.
