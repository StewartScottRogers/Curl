---
id: BL-6358
title: Fix AF-1008: AuthorityHasPort for an empty host with a port is untested
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6358 — Fix AF-1008: AuthorityHasPort for an empty host with a port is untested

## Goal

The defect the audit office reported as AF-1008 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1008 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Engine.UnitLibrary/UrlHandleParts.cs:154`

Location: `Curl.Engine.UnitLibrary/UrlHandleParts.cs:154`

'return colon > 0 && colon < hostAndPort.Length - 1;' mutated to 'colon >= 0' survived. A colon at index 0 needs an empty host, which CurlUrl allows under AllowEmptyHost (CurlUrl.TryParseAllowingEmptyHost). For such a URL with the scheme's default port, the Port getter ('!url.IsDefaultPort || AuthorityHasPort(url) ? url.Port : null') answers differently, and no test pins it.

Reproduction: the audit office's mutation test changed `Curl.Engine.UnitLibrary/UrlHandleParts.cs line 154` as the evidence above describes (the mutant operator is `>`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Engine.UnitLibrary/UrlHandleParts.cs line 154`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `ManagedCurlUrlHandleTests.SetUrl_EmptyHostBeforeAPathOfColonAndDefaultPortUnderNoAuthority_ReadsBackNoPort` (`http:///:80` under NoAuthority).


## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: a0eb82eb 9742157d.
- 2026-12-04: Added the test; mutant colon >= 0 fails it, reverted.
- 2026-12-04: Doing -> Done. test added
