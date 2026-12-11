---
id: BL-6307
title: Re-close GF-0010: A cookie set for a trailing-dot public suffix is sent, and a -b name=value cookie follows a redirect to another host
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6307 — Re-close GF-0010: A cookie set for a trailing-dot public suffix is sent, and a -b name=value cookie follows a redirect to another host

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0010 (A cookie set for a trailing-dot public suffix is sent, and a -b name=value cookie follows a redirect to another host), so a later gap analysis measures each of `behaviour:test1629`, `behaviour:test2015` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0010 ([BL-1803]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0010, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1629`, `behaviour:test2015`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Both items expect 'upstream test<N> passes'. test1629 actual: <verify><protocol> differs at byte 156 (line 10): expected an empty line, got 'Cookie: something=1'. The reply set 'Domain=co.uk.', which the PSL must refuse, and the reference curl exits 0 and sends no cookie. test2015 (-b 'test=yes' -x ... --location to a new host): expected an empty line, got 'Cookie: test=yes'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1629,2015

Suggestion, copied from the finding:

In Curl.Cookies.UnitLibrary: strip a trailing dot from both the Domain attribute and the request host before the PublicSuffixList check, so 'co.uk.' is refused as a public suffix. Bind a -b name=value cookie to the first URL's host, so it is not sent after a redirect to another host, as upstream test2015 expects.

## Acceptance criteria

- [x] `behaviour:test1629`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 92 bytes: HTTP/1.1 200 OK\x0D\x0AContent-Length: 6\x0D\x0ASet-Cookie: something=1; Domain=co.uk.; Path=/\x0D\x0A\x0D\x0A-foo-\x0A`, so the item measures `match`.
- [x] `behaviour:test2015`: Curl answers what curl 8.23.0 answers, `upstream test2015 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

No code change needed. On origin/work/dark-factory (9b34fdade8), Measure-UpstreamCases.cs against the 8.23.0 tests/data ran cases 1629 and 2015: both Passed on Windows (the earlier gap came from a run against curl 8.22.0). The trailing-dot Domain fix is in PublicSuffixList (WithoutTrailingDot) and is pinned by the unit test 'An ICANN suffix with a trailing dot (upstream test1629)'. No --ai-help change; no option touched. Gate check not needed: no library change.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 5d16d39e 5f2a74f4 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: upstream cases 1629 and 2015 both pass on Windows against the 8.23.0 tests/data; no code change.
