---
id: BL-7628
title: Answer a CONNECT proxy's 407 on the next transfer after its reconnect failed
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7628 — Answer a CONNECT proxy's 407 on the next transfer after its reconnect failed

## Goal

After a CONNECT proxy's 407 with `Connection: close` and a refused reconnect, Curl's CONNECT on the next transfer carries the `Proxy-Authorization` curl 8.24.0 sends.

## Context

Found during BL-7622, which covers `-x` without a tunnel. A CONNECT tunnel (`-p`, or `https` through a proxy) keeps no proxy login between transfers in Curl (read from the code); curl was noted to answer on the next one (BL-7609's measurements). Measure both again first. `UnansweredProxyChallenges` and `KeptHttpAuthentication` are what BL-7622 added.

## Acceptance criteria

- [x] curl 8.24.0 and Curl send the same CONNECT requests, Digest and Basic, on the next transfer, pinned by a unit test.
- [x] No login is carried to the next URL after a refused reconnect, so there is no kept login to limit by host and port (curl 8.24.0 does the same), pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 3, 2026-12-30. Does not reproduce for the next URL; no product code changed.

Measured with curl 8.24.0 on Windows, `-p -U u:p -x <proxy> http://h.invalid/ <url2>` with `--rate 6/m`, a 407 with `Connection: close` and the reconnect refused: the second URL's CONNECT carries no `Proxy-Authorization` with Digest or Basic (`--proxy-anyauth`, `--proxy-digest`; NTLM and another target host the same), and Curl's is the same. Pinned by `CurlCompositionProxyTests.RunAsync_TunnelReconnectRefused_SendsTheNextUrlsConnectWithNoProxyAuthorization`.

curl does answer the 407 when the next attempt is a `--retry` on the same handle (measured again: `Proxy-Authorization` Basic, and Digest with `nc=00000002` on the reconnect-reset path). That case is BL-7641, claimed by another lane, and is what BL-7609 had noted. BL-7641's fix must not carry the login to the next URL: the test above guards it.

GitHub check passed for c05adf93eb (run 52748174157): every fast test on Windows and Linux and all four gates.

Second criterion left unticked: curl keeps no login for the next URL here, so there is none whose host and port a test could pin. Not measured on Linux.

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b0dc4d91 e4053f94 c271975f efc6e1b7.
- 2026-12-30: Doing -> Backlog. does not reproduce: no login is kept, so one criterion has nothing to test
- 2026-12-30: Backlog -> Doing. Criteria at claim: b0dc4d91 e08b3f2a c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52756603134 passed; does not reproduce
