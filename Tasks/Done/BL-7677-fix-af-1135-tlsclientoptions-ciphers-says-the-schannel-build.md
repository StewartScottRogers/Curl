---
id: BL-7677
title: Fix AF-1135: TlsClientOptions.Ciphers says the Schannel build refuses any value with exit 59
priority: High
assignee: Claude
pipeline: docs
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7677 — Fix AF-1135: TlsClientOptions.Ciphers says the Schannel build refuses any value with exit 59

## Goal

The defect the audit office reported as AF-1135 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1135 (High, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:54`

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:54`

The doc comment says the 'Schannel build refuses any value with exit 59'. SchannelAlgorithmList.cs:88-98 returns exit 59 only for an entry naming no algorithm and exit 35 for a list Schannel accepts none of; line 97 returns null (accepted) when any named algorithm is in AcceptedAlgorithmIds. HandBuiltTlsProvider then offers the suites named. The project's Internals.md (ADR-0896) describes the code's behaviour, not the comment's.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs,Transfer/Networking/Curl.Networking.UnitLibrary/SchannelAlgorithmList.cs -Pattern 'refuses any value with exit 59|Exit 59 for an entry|AcceptedAlgorithmIds.Contains'
```

- Expected: The Ciphers comment states what SchannelAlgorithmList does: 59 for an unknown entry, 35 for a list Schannel accepts none of, otherwise the named suites are offered.
- Actual: The comment says any value is refused with exit 59, while SchannelAlgorithmList accepts a list naming an accepted algorithm.

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 5751f72b4d. Cause: the Ciphers doc comment predated ADR-0896/ADR-1245. Comment corrected; no behaviour change. Networking unit tests 8567 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
