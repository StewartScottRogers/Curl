---
id: BL-6732
title: Curl.Api: ratelimit-pace holds a request until the origin's rate-limit window resets, as the console does
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs, Hosts/Api/Curl.Api/Composition/CurlClient.Create.cs, Hosts/Api/Curl.Api/README.md, Hosts/Api/Curl.Api/Messages/CurlRequest.cs, Hosts/Api/Curl.Api.UnitTests/Composition/CurlClientRateLimitPaceTests.cs, Extended/Features/RateLimit/Curl.Extension.RateLimit.UnitLibrary/RateLimitExtension.cs, Extended/Features/RateLimit/Curl.Extension.RateLimit.UnitTests/RateLimitExtensionTests.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6732 — Curl.Api: ratelimit-pace holds a request until the origin's rate-limit window resets, as the console does

## Goal

Three requests with ratelimit-pace on one CurlClient against an origin allowing 2 per 3-second window all get 200, the third held until the window resets; if the pace state cannot live in Curl.Api, the option is refused with that reason instead of accepted and ignored.

## Context

Reported by the Surly book against Curl.Api 0.4.0-preview.19 (Z:\repos\Surly\Documentation\Bug-Reports\2026-12-11T1720-Curl-bug-report.md, Surly commit cbbca5cd); the console twin verifies, so the gap is Curl.Api's. Related: ADR-1625 (ExtensionOptions), BL-6724, BL-6726. Narrow `touches` to the files changed when claiming.

The report's section, verbatim:

> ## 2. `ratelimit-pace`: accepted and ignored
> 
> Against an in-process API that allows 2 requests per 3-second window and answers `RateLimit-Policy: "default";q=2;w=3` and, once the quota is used, `RateLimit: "default";r=0;t=3`, three requests with `ExtensionOptions = [new("ratelimit-pace", null)]` on one `CurlClient` give `200`, `200`, `429`, the third under 1 s after the first: the same as without the option. Also the same with no `t`, with a client per request, and with the three sent together through `Task.WhenAll`. The console's `--ratelimit-pace` waits and gets `200` three times.
> 
> Expected: `SendAsync` holds a request to an origin whose last answer used up the quota until the window resets, as the command line does; or, if the hold cannot outlive one request in Curl.Api, the option is refused with that reason rather than accepted.

## Acceptance criteria

- [x] The goal above holds, proven by MSTest unit tests in Curl.Api.UnitTests (fakes, no network) that reproduce the report first.
- [x] Behaviour, refusals and exit codes match the console; any design choice is recorded in an ADR.
- [x] Curl.Api's XML docs and README describe the change with one example; `--ai-help` is unchanged unless a command-line option changed.
- [x] Curl.Api stays at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

Tagged v0.4.0-preview.20 at master 702468ac14 on 2026-12-11; release run 48937235576 pushed the 16 packages to nuget.org; the surly session was told.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 99cb23b8 6a3d53d6 5433d2d1 a921fbe8 2f292a9f.
- 2026-12-11: Doing -> Blocked. waiting for the preview tag
- 2026-12-11: Blocked -> Doing. Criteria at claim: 99cb23b8 6a3d53d6 5433d2d1 a921fbe8 2f292a9f.
- 2026-12-11: Doing -> Done. v0.4.0-preview.20 released; surly told
