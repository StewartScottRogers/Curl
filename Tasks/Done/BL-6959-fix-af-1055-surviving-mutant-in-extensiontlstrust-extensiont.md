---
id: BL-6959
title: Fix AF-1055: Surviving mutant in ExtensionTlsTrust (ExtensionTlsTrust.cs:23): bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6959 — Fix AF-1055: Surviving mutant in ExtensionTlsTrust (ExtensionTlsTrust.cs:23): bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true

## Goal

The defect the audit office reported as AF-1055 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1055 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:23`

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:23`

Mutant bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true survived every test in the twin .UnitTests project (seed 875604 sample). The default is what every extension gets when no trust is given (ExtensionOptionValues.cs:24: tlsTrust ?? new ExtensionTlsTrust()). Flipping it turns certificate revocation checking off by default for extension TLS connections, and no test pins the default.

Reproduction: the audit office's mutation test changed `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs line 23` as the evidence above describes (the mutant operator is `false`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs line 23`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Added `ExtensionTlsTrustTests` in Curl.Extension.Abstractions.UnitTests. Applied the mutant by hand (`SkipRevocationCheck = true` at line 23): `Default_VerifiesCertificatesAndChecksRevocation` and `NoTrustGiven_OptionValuesUseTheVerifyingDefault` fail (2 failed, 190 passed); reverted, 192 of 192 pass. Test-only change; no production code touched.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 9f4224b9 9742157d.
- 2026-12-19: Doing -> Done. Test pins ExtensionTlsTrust defaults; mutant killed by hand
