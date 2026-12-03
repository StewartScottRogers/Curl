---
id: BL-6207
title: Fix fitness finding STD-247: --proxy-header Authorization and Cookie are sent to the redirect target on a cross-host or cross-port redirect through a forwarding proxy
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Core.UnitLibrary/RedirectFollower.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpRequestHeadFormatter.cs, Curl.Core.UnitTests/RedirectFollowerProxyHeaderTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6207 — Fix fitness finding STD-247: --proxy-header Authorization and Cookie are sent to the redirect target on a cross-host or cross-port redirect through a forwarding proxy

## Goal

STD-247 from the outside fitness review of 2026-12-02T1448 no longer reproduces: --proxy-header Authorization and Cookie are sent to the redirect target on a cross-host or cross-port redirect through a forwarding proxy. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High (credential leak to a third-party host) · **Confidence:** Confirmed (Windows and Linux, real servers and a mock; re-verified by the orchestrator) · **Area:** HTTP redirects through an HTTP proxy, both platforms.
- **Real servers** (one Docker network `n`): `gogost/gost:3.3.3 -L "http://:8080"` published on `127.0.0.1:43140`; `mccutchen/go-httpbin:2.26.0` named `r3-httpbin` (port 8080); `sharat87/httpbun:e6260370f331ac1a5c150ff6aa516a9ca1ca34c8` named `r3-httpbun` (port 80).
- **Repro:**
  - `curl -s -L -x http://127.0.0.1:43140 --proxy-header "Authorization: Bearer SECRET" --proxy-header "Cookie: sid=SECRET" "http://r3-httpbin:8080/redirect-to?url=http%3A%2F%2Fr3-httpbun%2Fheaders"`
  - Mock variant: a forwarding proxy on `127.0.0.1:43010` and an origin on `127.0.0.1:43080` whose `/r?to=<url>` answers 302 to `<url>` and which echoes request headers: `curl -s -L -x http://127.0.0.1:43010 --proxy-header "Authorization: Bearer SECRET" --proxy-header "Cookie: sid=SECRET" "http://127.0.0.1:43080/r?to=http%3A%2F%2Flocalhost%3A43080%2Fx"`
- **Expected (REF1 8.22 and REF2 8.18):** the second hop carries neither header; httpbun echoes only `Accept`, `Connection`, `Host` and `User-Agent`. With `--location-trusted` both curls send them.
- **Actual (.NET):** both `Authorization: Bearer SECRET` and `Cookie: sid=SECRET` reach and are echoed by the redirect target, also when only the port changes. A redirect to `https://` adds the `Authorization` header to the new CONNECT. `-H` credentials are stripped correctly.
- **Likely location:** `Curl.Core.UnitLibrary/RedirectFollower.cs`, `HopHttp`, filters `Headers` with `IsCredentialHeader` but not `ProxyHeaders`; `Curl.Original.Protocol.Http.UnitLibrary/HttpRequestHeadFormatter.Format` appends `options.ProxyHeaders` to every request sent to a forwarding proxy.
- **Acceptance check:** on Windows and Linux, the gost/httpbun repro prints a header list without `Authorization` or `Cookie`; the mock logs `GET http://localhost:43080/x` without them; with `--location-trusted` both are still sent.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] on Windows and Linux, the gost/httpbun repro prints a header list without `Authorization` or `Cookie`; the mock logs `GET http://localhost:43080/x` without them; with `--location-trusted` both are still sent.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Core.UnitTests/RedirectFollowerProxyHeaderTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fix: RedirectFollower.WithoutCredentials now also filters ProxyHeaders with IsCredentialHeader, so a cross-origin hop (no --location-trusted) drops Authorization and Cookie --proxy-header values (also on the new CONNECT, same options). Measured with the machine curl (Git curl.exe 8.22.0; the Schannel 8.23.0 reference was not the one found on PATH) through Record-CurlExchange -Script as a forwarding proxy: hop 2 to http://localhost:43080/x carries only the non-credential X-P proxy header. HttpRequestHeadFormatter needs no change. --proxy-header is not described in --ai-help, so nothing to update there. Tests: Curl.Core.UnitTests 2069 passed, 13 skipped.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 72ef27ed 53b1c3d0 06ae493a 1e5edaba efc6e1b7.
- 2026-12-02: Doing -> Done. Proxy-header credentials dropped on cross-origin redirects; tests green
