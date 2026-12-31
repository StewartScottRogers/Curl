---
id: BL-7678
title: Fix AF-1136: TlsClientOptions.AllowEarlyData says no provider applies it, but the hand-built provider does
priority: High
assignee: Claude
pipeline: docs
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7678 — Fix AF-1136: TlsClientOptions.AllowEarlyData says no provider applies it, but the hand-built provider does

## Goal

The defect the audit office reported as AF-1136 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1136 (High, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:119`

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:119`

The doc comment ends 'neither provider applies it yet'. HandBuiltTlsProvider.cs:871 applies it: `_options.AllowEarlyData && OffersTls13 && EarlyDataProtocolOf(session) is { } protocol && ...`. TlsClientRouting.cs:32 also routes a connection on `options.AllowEarlyData` with the reason '--tls-earlydata sends 0-RTT early data'. An agent reading the comment would conclude the option has no effect or still has to be built.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs,Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs -Pattern 'neither provider applies it yet|_options.AllowEarlyData'
```

- Expected: The comment says the hand-built provider applies the option.
- Actual: The comment says 'neither provider applies it yet' and HandBuiltTlsProvider.cs:871 applies it.

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 041fed488a. Cause: the AllowEarlyData doc comment predated BL-1105. Comment corrected; no behaviour change. Networking unit tests 8567 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
