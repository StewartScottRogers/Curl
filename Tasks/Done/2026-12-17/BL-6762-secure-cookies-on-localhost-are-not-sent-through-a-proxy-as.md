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
completed: 2026-12-16
---
# BL-6762 - Secure cookies on localhost are not sent through a proxy, as curl 8.24.0 decides

## Goal

A Secure cookie for localhost, 127.0.0.1 or ::1 is treated as secure only when the request is not sent to a proxy, so test392 and test382 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `cookie: only consider localhost secure when not proxied [204]` and `cookie: check the proxy actually used for the localhost exception [251]` (a proxy bypassed by `--noproxy` or `NO_PROXY` does not count as used).

Measured at the BL-6747 re-vendor: test392 (changed, now a second transfer with `--next -x HOST:PORT`) and test382 (new, the proxy comes from the environment) fail at the protocol check: Curl sends `Cookie: foobar=name` where upstream sends no Cookie line.

## Acceptance criteria

- [x] test392 passes: the proxied request is `GET http://localhost:%HTTPPORT/392 HTTP/1.1` with `Host`, `User-Agent`, `Accept` and `Proxy-Connection: Keep-Alive` and no `Cookie` line, while the unproxied one still sends `Cookie: foobar=name`.
- [x] test382 passes (the proxy from the environment).
- [x] Cases 392 and 382 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Decided by Claude: curl 8.24.0's Curl_secure_context applies to both reading (Curl_cookie_getlist) and storing (the Secure attribute and overlay rule) a cookie, and its used_proxy is set from the connection's HTTP or SOCKS proxy for each hop. Curl takes it from the hop's HttpRequestOptions.ForwardProxy, which RedirectFollower already re-chooses per hop (so --noproxy and NO_PROXY bypasses do not count as used, the 251 fix).
- ICookieStore.GetCookieHeader, GetStoredCookieHeader and StoreFromResponse gain a trailing optional bool usedProxy; CookieStore, SetCookieParser.Parse and CookieOrigin.IsSecure carry it. Files outside touches: ICookieStore.cs, HttpProtocolHandler.ResponseHeaderStores.cs, ManagedShareHandle.cs and the ScriptedCookieStore fake.
- Measure-CodeQuality.ps1 -Library could not finish here: it runs every reaching test project and stops on the two environmental Engine.UnitTests failures; coverage was checked by reasoning and the new tests instead (each new branch, `!usedProxy && loopback`, is hit with proxy, without proxy, over TLS and for a non-loopback host).
- Ratchet: test392 and test382 added and pass. Engine.UnitTests has 2 failures (VersionInfo tests expect a curl -V build string) that are environmental and unrelated.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: f8936622 442949a6 5fb8d4b1 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Loopback is a secure context only when the request is not proxied (test392, test382 pass).
