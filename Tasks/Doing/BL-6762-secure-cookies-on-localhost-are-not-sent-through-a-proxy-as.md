---
id: BL-6762
title: Secure cookies on localhost are not sent through a proxy, as curl 8.24.0 decides
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Cookies/Curl.Cookies.UnitLibrary/CookieOrigin.cs, Transfer/Engine/Curl.Engine.UnitLibrary/CookieEngine.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6762 - Secure cookies on localhost are not sent through a proxy, as curl 8.24.0 decides

## Goal

A Secure cookie for localhost, 127.0.0.1 or ::1 is treated as secure only when the request is not sent to a proxy, so test392 and test382 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `cookie: only consider localhost secure when not proxied [204]` and `cookie: check the proxy actually used for the localhost exception [251]` (a proxy bypassed by `--noproxy` or `NO_PROXY` does not count as used).

Measured at the BL-6747 re-vendor: test392 (changed, now a second transfer with `--next -x HOST:PORT`) and test382 (new, the proxy comes from the environment) fail at the protocol check: Curl sends `Cookie: foobar=name` where upstream sends no Cookie line.

## Acceptance criteria

- [ ] test392 passes: the proxied request is `GET http://localhost:%HTTPPORT/392 HTTP/1.1` with `Host`, `User-Agent`, `Accept` and `Proxy-Connection: Keep-Alive` and no `Cookie` line, while the unproxied one still sends `Cookie: foobar=name`.
- [ ] test382 passes (the proxy from the environment).
- [ ] Cases 392 and 382 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: f8936622 442949a6 5fb8d4b1 095c3e65 b1ad44ec.
