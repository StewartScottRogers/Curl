---
id: BL-6958
title: Fix AF-1054: Surviving mutant in PrefixMatches (NoProxyList.cs:98): bits <= addressBits -> bits < addressBits
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6958 — Fix AF-1054: Surviving mutant in PrefixMatches (NoProxyList.cs:98): bits <= addressBits -> bits < addressBits

## Goal

The defect the audit office reported as AF-1054 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1054 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:98`

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:98`

Mutant bits <= addressBits -> bits < addressBits survived every test in the twin .UnitTests project (seed 875604 sample). With <, a full-length CIDR noproxy entry (/32 for IPv4, /128 for IPv6) no longer matches its own address, so a request an extension sends to that host goes through the proxy instead of directly. NoProxyListTests has no full-length-prefix row.

Reproduction: the audit office's mutation test changed `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs line 98` as the evidence above describes (the mutant operator is `<=`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs line 98`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Added two DataRows to NoProxyListTests.Exempts_HostTheListExempts_IsTrue: "10.0.0.5/32" vs 10.0.0.5 and "2001:db8::1/128" vs 2001:db8::1. With `bits <= addressBits` changed to `<` by hand, both rows fail (2 failed, 187 passed); reverted, all 189 pass. No production code changed.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 58f8e838 9742157d.
- 2026-12-19: Doing -> Done. Added /32 and /128 full-length CIDR rows to NoProxyListTests; they fail with the mutant, pass reverted
