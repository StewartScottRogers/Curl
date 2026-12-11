---
id: BL-6330
title: Re-close GF-0108: A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
requirement: none
created: 2026-12-03
completed:
---
# BL-6330 — Re-close GF-0108: A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0108 (A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent), so a later gap analysis measures each of `behaviour:test2582` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0108 ([BL-6261]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0108, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2582`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test2582 (-b file holding 'my-machine FALSE / FALSE 0 world crazy', GET http://my-machine/): <verify><protocol> differs at byte 81 (line 5): expected "Cookie: world=crazy", got the end of the request head. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 2582

Suggestion, copied from the finding:

In Curl.Cookies.UnitLibrary, change CookieStore.IsSetOnPublicSuffix and PublicSuffixList.IsCookieFileDomainAcceptable so that a cookie-file domain of a single label, read without tailmatch (a host-only cookie), is kept. libpsl's implicit '*' rule must not drop it. curl 8.23.0 sends it to the host of that exact name. Keep test409's drop of a real listed public suffix.

## Acceptance criteria

- [ ] `behaviour:test2582`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
