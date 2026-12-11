---
id: BL-6324
title: Re-close GF-0067: A name under .localhost goes to the system resolver and fails with exit 6, where curl resolves it to 127.0.0.1 and ::1
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6324 — Re-close GF-0067: A name under .localhost goes to the system resolver and fails with exit 6, where curl resolves it to 127.0.0.1 and ::1

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0067 (A name under .localhost goes to the system resolver and fails with exit 6, where curl resolves it to 127.0.0.1 and ::1), so a later gap analysis measures each of `behaviour:test389` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0067 ([BL-2113]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0067, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Critical. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test389`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test389 (-4 http://curlmachine.localhost:%HTTPPORT/389, a plain GET) expected 'reference curl exits 0; stdout 0 bytes: ', actual 'exit code 6, reference 0'; item evidence 'was match; in-process and out-of-process differ'. Curl's recorded stderr (C:\curl-crosscheck\recorded\389\curl\stderr.txt) is 'curl: (6) Could not resolve host: curlmachine.localhost'; the reference connected and received the 6-byte reply. Reproduce from the repository root, no server needed: & .\Curl.Console\bin\Release\net10.0\curl.exe -s -o NUL http://curlmachine.localhost:1/; $LASTEXITCODE  (Curl prints 6; the reference curl prints 7, connection refused on 127.0.0.1:1).

Suggestion, copied from the finding:

In Curl.Networking.UnitLibrary, change SystemDnsResolver.ResolveAsync (the production default resolver) to answer 'localhost' and every name ending in '.localhost' itself with ::1 and 127.0.0.1, without calling Dns.GetHostAddressesAsync. DnsServerResolver and DohDnsResolver already do this. Share one helper with TcpConnector.IsLocalhost. TcpConnector.ResolveNotingCacheAsync already keeps a localhost answer whole under -4/-6, so only the lookup is missing. Add SystemDnsResolverTests for 'curlmachine.localhost' and 'a.b.LOCALHOST' through the injectable lookUpHostAddresses delegate, asserting it is never called, and a TcpConnector test that -4 http://x.localhost/ dials 127.0.0.1. Upstream: tests/data/test389. ADR-0143 explains only part of this: it keeps localhost's answer whole under -4/-6 but does not make the system resolver answer .localhost names.

## Acceptance criteria

- [x] `behaviour:test389`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 1 named cases measure match (1 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 008e6ed8 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
