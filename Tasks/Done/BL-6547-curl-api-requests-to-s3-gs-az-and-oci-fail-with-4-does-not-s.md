---
id: BL-6547
title: Curl.Api requests to s3, gs, az and oci fail with 4 'does not support -A/--user-agent' under default options (regression in v0.4.0-preview.14, Surly report 2026-12-07T1552)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/UnsentRequestOptionRefusal.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Hosts/Api/Curl.Api/Client, Hosts/Api/Curl.Api/Options/Protocol/CurlHttpOptions.cs, Hosts/Api/Curl.Api/Messages/CurlClient.SendAsync.cs, Hosts/Api/Curl.Api/Stores/CurlStores.cs, Hosts/Api/Curl.Api.UnitTests, Documentation/Planning/Decisions/ADR-1557-the-storage-schemes-refuse-z-b-a-and-e-with-exit-4-and-s3-and-oci-refuse-oauth2-bearer-with-exit-2.md]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6547 — Curl.Api requests to s3, gs, az and oci fail with 4 'does not support -A/--user-agent' under default options (regression in v0.4.0-preview.14, Surly report 2026-12-07T1552)

## Goal

A `Curl.Api` (and `Libcurl`) request to `s3://`, `gs://`, `az://`, `abfs(s)://` or `oci://` that does not itself ask for a user agent reaches the network again, as on v0.4.0-preview.13, while the console's explicit `-A` stays refused as ADR-1557 decided.

## Context

Regression reported by the Surly book on 2026-12-07 (`Z:\repos\Surly\Documentation\Bug-Reports\2026-12-07T1552-Curl-bug-report.md`, book CI run 47924588206): on v0.4.0-preview.14 every `CurlClient` request over these schemes fails before connecting with `4 NotBuiltIn: <scheme>:// does not support -A/--user-agent; it signs its own request and sends no conditional, cookie, user-agent or referer header`, with default options. 15 book recipes broke on all three platforms; the console and Curl.Mcp are unaffected. The report has a 20-line `ua.cs` repro with preview.13 and preview.14 output side by side.

Cause (from a first read, confirm it): BL-6527 (EXT-170, ADR-1557, commit `097c31080a`) added `UnsentRequestOptionRefusal`, which refuses `context.Http.UserAgent is not null`. `CurlClient` copies `CurlClientOptions.UserAgent` into every request's `Http` (`Hosts/Api/Curl.Api/Client/CurlClient.cs:82`, `CurlHttpOptions.cs:139-144`), so a client-wide default user agent, set or defaulted by the client and not by this request, now trips the refusal. Check the default of `CurlClientOptions.UserAgent` and what `Libcurl` sets for `CURLOPT_USERAGENT`.

Decide (ADR-1557 amendment, "Decided by Claude under Stewart's delegation") how the API hosts treat a user agent on these schemes: the simplest drop-in answer is that a client-wide default user agent is ignored for these schemes (they send no User-Agent, as before preview.14), and only an explicit per-request or command-line `-A` is refused - or, if the hosts cannot tell the two apart, that the API hosts never refuse a user agent on them. Keep the console's `-A` refusal and the `-z`, `-b`, `-e` refusals.

## Acceptance criteria

- [x] The report's `ua.cs` repro, pointed at a local build of this commit (project reference to `Curl.Api` instead of the nuget package), prints the preview.13 lines (`7 CouldntConnect` for s3 and gs, `67 LoginDenied` for az, `3 UrlMalformat` for oci), and Notes show the output.
- [x] A focused unit test in `Hosts/Api/Curl.Api.UnitTests` (`StorageSchemeDefaultUserAgentTests.cs`) pins that a `CurlClient` with default options, and one with `CurlClientOptions.UserAgent` set, reaches the connector for each of s3, gs, az and oci.
- [x] The console still refuses `curl -A x s3://...` with exit 4, pinned by the existing EXT-170 tests, which stay green.
- [x] ADR-1557 records the decision for the API hosts and `Libcurl`.
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed projects, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library (Curl.Protocol.Abstractions may be left to CI if its measure runs past 45 minutes; say so).
- [x] When this is on a green `master`, the next numbered preview is tagged and the `surly-*` session is told the tag and commit.

## Notes

**Cause (confirmed, not the one first guessed).** `CurlClientOptions.UserAgent` defaults to null, so the client does not copy a user agent by default. Instead the engine gives every non-tool perform (Curl.Api, Libcurl, Curl.Mcp's transfer tool) that sets no `CURLOPT_USERAGENT` an empty user agent (`ManagedEasyTransfer.WithoutDefaultUserAgent`, ADR-0659: libcurl sends no `User-Agent`). BL-6527's `UnsentRequestOptionRefusal` refused any non-null `UserAgent`, so the empty one tripped `-A/--user-agent`. The console was not affected because it runs with `ToolSettings` and leaves the user agent null without `-A`. Curl.Mcp's `transfer` tool and Libcurl with no `CURLOPT_USERAGENT` were affected the same way. A second, related case, found while checking the other refused options: once a `CurlClient`'s stores exist (`client.Cookies`/`Stores` touched, or `CurlClientOptions.Stores` set), `CurlStores.ApplyTo` adds an empty cookie file name to turn the cookie engine on. That made every storage-scheme request fail as `-b/--cookie`, which a probe test confirmed. By default the API hosts set no cookie string, referer, auto-referer or time condition.

**Decision (ADR-1557 amendment, decided by Claude under Stewart's delegation).** Only what a request or handle sets for itself is refused. An empty user agent asks for none and is not refused. A client-wide user agent and the client's cookie store are defaults, so on s3/gs/az/abfs/abfss/oci they are left out instead of refused. The console's `-A x`, `-z`, `-b` and `-e` stay refused. So do `CurlRequest.Http.UserAgent`, `Cookie`, `Referer` and the like, and Libcurl's own non-empty `CURLOPT_USERAGENT`.

**Fix.**
- `UnsentRequestOptionRefusal` refuses only a non-empty user agent.
- New `Hosts/Api/Curl.Api/Client/SignedStorageSchemes.cs`: on those schemes `CurlClient.TrySetUp` keeps only the request's own `Http.UserAgent`.
- `CurlStores.ApplyTo` keeps the handle's own cookie files on those schemes. The store's cookie list is still applied, so its cookies survive the transfer, and a test pins that.
- `CurlClientOptions.UserAgent`'s doc comment says so.

**Measured.**
- Surly's `ua.cs` repro, with `#:project Z:/repos/Curl.lanes/sess-1/Hosts/Api/Curl.Api/Curl.Api.csproj` in place of the package, printed:
  ```
  s3://photos/hello.txt: 7 CouldntConnect: Failed to connect to photos.s3.us-east-1.amazonaws.com:443 via 127.0.0.1:9 after 24 ms: Could not connect to server
  gs://photos/hello.txt: 7 CouldntConnect: Failed to connect to storage.googleapis.com:443 via 127.0.0.1:9 after 1 ms: Could not connect to server
  az://photos/hello.txt: 67 LoginDenied: The account key is not base64.
  oci://127.0.0.1:9/v2/: 3 UrlMalformat: The oci:// URL's path is not a repository name followed by :tag or @digest.
  ```
- `StorageSchemeDefaultUserAgentTests` (19 cases) failed on the unfixed refusal and pass with the fix.
- `dotnet build Curl.slnx -warnaserror` is clean.
- Fast tests are green for Curl.Api.UnitTests (1060), Curl.Protocol.Abstractions.UnitTests (1824), Libcurl.UnitTests (1592), Curl.Console.UnitTests (3692), and the S3 (209, `FitnessExt170Tests` included), GCS (190), Azure (286) and OCI (254) tests.
- `Measure-CodeQuality.ps1 -Library Curl.Api`: 0 failing members. `-Library Curl.Protocol.Abstractions.UnitLibrary` was stopped after 45 minutes without a result and is left to CI's quality job; its change is one condition, covered by `RefusalOf_UserAgent_NamesUserAgentOption` and `RefusalOf_EmptyUserAgent_IsNull`. `dotnet format --verify-no-changes` is clean on the changed files.

**Not measured.**
- Linux and macOS (left to CI).
- The repro against the published packages.
- Curl.Mcp's transfer tool on these schemes: the refusal change covers it, but no Mcp test pins it.

**Waiting:** the last criterion (tag the next numbered preview and tell the `surly-*` session) belongs to the coordinator. This task stays in Doing until then.- 2026-12-07: merged to master in PR #476 (CI green on Windows, Linux and macOS at `c92693801a`), tagged `v0.4.0-preview.15` at `84fd97cf7d`; release run 47963410461 published 25 assets and pushed the 16 packages to nuget.org, and the surly session was told the tag and commit.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 22cb038b 7df5cf6f 57e1ff07 ec42a88f b3e3210a b8c00cc2 f95d8a62.
- 2026-12-07: Doing -> Done. Fixed, released as v0.4.0-preview.15 and the surly session told
