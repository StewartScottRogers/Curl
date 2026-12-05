---
id: BL-6256
title: Close GF-0103: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6256 — Close GF-0103: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0103 (A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'), so a later gap analysis measures each of `behaviour:test423` as `match`.

## Context

- Finding: GF-0103, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test423`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Cross-check (was match; in-process and out-of-process differ), actual 'stderr differs'. Expected 'reference curl exits 0; stdout 134 bytes'; stdout and the exit code match. For the URL argument "local host", the reference writes 'curl: (3) URL rejected: Bad hostname' and Curl writes 'curl: (3) URL rejected: Malformed input to a URL function'. Reproduce: Record-CurlExchange.ps1 with test423's command line (tests/data/test423).

Suggestion, copied from the finding:

In Curl.Protocol.Abstractions.UnitLibrary/CurlUrlParser.cs, stop IsMalformedInput from rejecting a blank that sits inside the authority's host. Let the host check reject it as CurlUrlRejection.BadHostname, as curl 8.23.0's urlapi does. Keep MalformedInput for a blank in the scheme, user info, path, query or fragment. Check that Curl.Engine.UnitLibrary/ManagedCurlUrlHandle (HoldsDisallowedSpace) still agrees with libtest 1560's tables.

## Acceptance criteria

- [x] `behaviour:test423`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 134 bytes: 127.0.0.1+/423+http+uuuu+pppp+18990+qqqq+ffff\x0Ahello2000+/423+h55p+++1+qqqq+ffff\x0A+++++++\x0A127.0.0.1+/423+http+u22u+p22p+18990+qqqq+ffff\x0A`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- CurlUrlParser.IsMalformedInput now lets a blank in the authority host (after the last @, before the last colon) through, so the host check answers Bad hostname; blanks elsewhere (user, port, path, query, fragment, file URLs) stay Malformed input. Upstream test423 passes through the manual runner (it was already in PassingUpstreamCases.txt); the built curl prints "Bad hostname" for "local host", as the 8.23.0 reference does.
- A scheme-less blank before the first colon (ht tp://x/) now reads as host plus port and gives the port error, as the 8.23.0 reference does; five older tests pinned to 8.22 text were updated to the measured 8.23.0 answers.
- Not done (out of scope): 8.23.0 answers Bad user, Bad path, Bad query, Bad fragment for blanks there and checks credentials (exit 67) before them; Curl keeps Malformed input. ManagedCurlUrlHandle.HoldsDisallowedSpace untouched (URL API junkscan, libtest 1560 tables unaffected: Engine tests green).
- Tests: Protocol.Abstractions 1671 passed, Core 2077, Console 3593, Engine 3364, Conformance 4418, Conformance.Extended 1737 (its url-space case now Bad hostname), Libcurl 1561, Api 1040; none failed. Two Curl.Networking certificate-chain tests (JudgeCertificateOfClientCertificateRequest_Intermediate*) fail on this machine with an X509Chain build error, unrelated to URLs.
- Quality: Measure-CodeQuality.ps1 -Library Curl.Protocol.Abstractions.UnitLibrary, 0 failing members (100% line, 100% branch, CRAP 10), scored from fresh coverage of the seven test projects above because the full dependents run stops on the unrelated Networking failures.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fd0cbfc1 1fd5de8c 28346828.
- 2026-12-03: Doing -> Done. Fixed in CurlUrlParser; blank in host now Bad hostname, matching curl 8.23.0
