---
id: BL-6261
title: Close GF-0108: A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6261 — Close GF-0108: A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0108 (A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent), so a later gap analysis measures each of `behaviour:test2582` as `match`.

## Context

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

- [x] `behaviour:test2582`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- Measured: the local reference (Git for Windows curl, libpsl 0.21.5, `-V` says 8.23.0, sends User-Agent curl/8.22.0) still drops `my-machine FALSE` from a `-b` file (`PSL check set-cookie`, then `cookie 'world' dropped`, no Cookie header). Upstream 8.23.0's test2582 data (in Curl.Conformance.UnitTests CurlTestCases) expects `Cookie: world=crazy`. Followed the test data and the finding: a host-only (`FALSE`) `-b` line whose domain is one non-empty label no list rule names is kept; tailmatching lines, listed labels (`com`, `uk`), `co.uk` and `github.io` are still dropped (test409 unchanged).
- Changed `PublicSuffixList.IsCookieFileDomainAcceptable` (new `includesSubdomains` parameter) and its caller in `CookieStore`. Unit tests in Curl.Cookies.UnitTests pin the kept and dropped cases and a sent Cookie header. Bracketed `[::1] FALSE` moves from dropped to kept (an unlisted single label).
- The first box stays open: only a later gap run can confirm that `behaviour:test2582` measures `match`.
- **Correction, 2026-12-02 (interactive session).** The measurement in the first bullet was taken with the 8.22.0 curl on PATH, as its `User-Agent: curl/8.22.0` shows. The 8.23.0 reference (`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1.2\ucrt64\bin\curl.exe`, `User-Agent: curl/8.23.0`) was then run against a loopback server with a `-b` file line `my-machine FALSE / FALSE 0 world crazy` and `--resolve my-machine:<port>:127.0.0.1`. It sends `Cookie: world=crazy`. So curl 8.23.0 agrees with the upstream test data and with this fix, and the change from 8.22.0 is part of the 8.23.0 release.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 33763ad9 1fd5de8c 28346828.
- 2026-12-02: Doing -> Done. Fix 8e6653fffc matches curl 8.23.0 (measured); test2582 passes and is on the ratchet. No option changed.
