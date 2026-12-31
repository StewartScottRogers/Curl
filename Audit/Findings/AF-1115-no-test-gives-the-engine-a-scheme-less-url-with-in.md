---
id: AF-1115
title: No test gives the engine a scheme-less URL with :// in its query
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:IsSchemeText-and:surviving-mutant
reproduction: mutation Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:384:&&
task: BL-7657
tasks: BL-7657
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1115 - No test gives the engine a scheme-less URL with :// in its query

## Summary

Medium finding from the quality auditor at `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:384`: No test gives the engine a scheme-less URL with :// in its query.

## Evidence

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:384`

`char.IsAsciiLetter(text[0]) && text.IndexOfAnyExcept(SchemeCharacters) < 0` survives with `||`. For `example.com/r?u=http://x` the text before the first colon is `example.com/r?u=http`; the mutant takes it as an explicit scheme, so IsExtensionUrl calls a plain HTTP URL an extension's, and PostFieldsDataOf hands its CURLOPT_POSTFIELDS over as extension data.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:384:&& -Member IsSchemeText -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
