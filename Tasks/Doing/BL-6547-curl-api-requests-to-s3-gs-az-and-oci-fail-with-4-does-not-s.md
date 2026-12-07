---
id: BL-6547
title: Curl.Api requests to s3, gs, az and oci fail with 4 'does not support -A/--user-agent' under default options (regression in v0.4.0-preview.14, Surly report 2026-12-07T1552)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/UnsentRequestOptionRefusal.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Hosts/Api/Curl.Api/Client, Hosts/Api/Curl.Api/Options/Protocol/CurlHttpOptions.cs, Hosts/Api/Curl.Api.UnitTests]
requirement: none
created: 2026-12-07
completed:
---
# BL-6547 — Curl.Api requests to s3, gs, az and oci fail with 4 'does not support -A/--user-agent' under default options (regression in v0.4.0-preview.14, Surly report 2026-12-07T1552)

## Goal

A `Curl.Api` (and `Libcurl`) request to `s3://`, `gs://`, `az://`, `abfs(s)://` or `oci://` that does not itself ask for a user agent reaches the network again, as on v0.4.0-preview.13, while the console's explicit `-A` stays refused as ADR-1557 decided.

## Context

Regression reported by the Surly book on 2026-12-07 (`Z:\repos\Surly\Documentation\Bug-Reports\2026-12-07T1552-Curl-bug-report.md`, book CI run 47924588206): on v0.4.0-preview.14 every `CurlClient` request over these schemes fails before connecting with `4 NotBuiltIn: <scheme>:// does not support -A/--user-agent; it signs its own request and sends no conditional, cookie, user-agent or referer header`, with default options. 15 book recipes broke on all three platforms; the console and Curl.Mcp are unaffected. The report has a 20-line `ua.cs` repro with preview.13 and preview.14 output side by side.

Cause (from a first read, confirm it): BL-6527 (EXT-170, ADR-1557, commit `097c31080a`) added `UnsentRequestOptionRefusal`, which refuses `context.Http.UserAgent is not null`. `CurlClient` copies `CurlClientOptions.UserAgent` into every request's `Http` (`Hosts/Api/Curl.Api/Client/CurlClient.cs:82`, `CurlHttpOptions.cs:139-144`), so a client-wide default user agent, set or defaulted by the client and not by this request, now trips the refusal. Check the default of `CurlClientOptions.UserAgent` and what `Libcurl` sets for `CURLOPT_USERAGENT`.

Decide (ADR-1557 amendment, "Decided by Claude under Stewart's delegation") how the API hosts treat a user agent on these schemes: the simplest drop-in answer is that a client-wide default user agent is ignored for these schemes (they send no User-Agent, as before preview.14), and only an explicit per-request or command-line `-A` is refused - or, if the hosts cannot tell the two apart, that the API hosts never refuse a user agent on them. Keep the console's `-A` refusal and the `-z`, `-b`, `-e` refusals.

## Acceptance criteria

- [ ] The report's `ua.cs` repro, pointed at a local build of this commit (project reference to `Curl.Api` instead of the nuget package), prints the preview.13 lines (`7 CouldntConnect` for s3 and gs, `67 LoginDenied` for az, `3 UrlMalformat` for oci), and Notes show the output.
- [ ] A focused unit test in `Hosts/Api/Curl.Api.UnitTests` (`StorageSchemeDefaultUserAgentTests.cs`) pins that a `CurlClient` with default options, and one with `CurlClientOptions.UserAgent` set, reaches the connector for each of s3, gs, az and oci.
- [ ] The console still refuses `curl -A x s3://...` with exit 4, pinned by the existing EXT-170 tests, which stay green.
- [ ] ADR-1557 records the decision for the API hosts and `Libcurl`.
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed projects, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library (Curl.Protocol.Abstractions may be left to CI if its measure runs past 45 minutes; say so).
- [ ] When this is on a green `master`, the next numbered preview is tagged and the `surly-*` session is told the tag and commit.

## Notes
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 22cb038b 7df5cf6f 57e1ff07 ec42a88f b3e3210a b8c00cc2 f95d8a62.
