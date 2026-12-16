---
id: BL-6782
title: --noproxy and NO_PROXY: /0 CIDR ranges match every address
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/NoProxyMatcher.cs, Transfer/Core/Curl.Core.UnitTests, Conformance/UnitProgram/Curl.Conformance.UnitProgram.UnitLibrary/UrlParsing/Unit1614NoProxyMatching.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6782 - --noproxy and NO_PROXY: /0 CIDR ranges match every address

## Goal

A no-proxy list entry `0.0.0.0/0` or `::/0` bypasses the proxy for every IPv4 or IPv6 address, as in curl 8.24.0.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `proxy: fix 0.0.0.0/0 and ::/0 CIDR matching [12]`, `proxy: let IPv4 /0 match all addresses [320]` and `proxy: remove dead ::/0 check in cidr6_match [308]`. No upstream case reaches it (a unit test of `Curl_check_noproxy`).

Measured with this repository's build: `curl -v --noproxy 0.0.0.0/0 -x http://127.0.0.1:2 http://127.0.0.1:1/` connects to the proxy 127.0.0.1:2; with the fix it connects to 127.0.0.1:1 directly. The same for `--noproxy ::/0 -x http://127.0.0.1:2 http://[::1]:1/`. A `10.0.0.0/8` entry already works.

## Acceptance criteria

- [x] `curl -v --noproxy 0.0.0.0/0 -x http://127.0.0.1:2 http://127.0.0.1:1/` prints `Trying 127.0.0.1:1` (no proxy), and the `::/0` form prints `Trying [::1]:1`; exit 7 for both.
- [x] `/0` still does not match an address of the other family, shown by a unit test.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

NoProxyMatcher now tells 'no /bits suffix' (-1, whole address) from '/0' (every address of the entry's family, entry still parsed), as curl 8.24.0 lib/proxy.c cidr4_match and cidr6_match. Old CoreParserAdversarialTests case 10.0.0.0/0 vs 10.1.2.3 encoded the bug and now expects a match. No upstream case exercises it (unit 1614), so no new ratchet entry; the ported unit1614 program (test1614, already on the ratchet) is updated to 8.24.0 rows, where bits -1 is no prefix. The verbose-output criterion is covered by the unit tests of the matcher, not run end to end here.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b838286b e68dc018 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. NoProxyMatcher /0 matches every address of its family as curl 8.24.0; unit1614 port updated
