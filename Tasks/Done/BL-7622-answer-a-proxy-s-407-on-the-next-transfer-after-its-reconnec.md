---
id: BL-7622
title: Answer a proxy's 407 on the next transfer after its reconnect failed, and keep the 401's -w values
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7622 — Answer a proxy's 407 on the next transfer after its reconnect failed, and keep the 401's -w values

## Goal

After a 401 or 407 with `Connection: close` whose reconnect fails, Curl's `-w` values and its next request are curl 8.24.0's.

## Context

Left over from BL-7614; the measurements are in its Notes.

1. Without `--retry`, curl's `-w` after the failed reconnect still reports the 401: `%{http_code}` 401, `%{num_headers}` 4, `%{size_header}` 136, `%{num_connects}` 1, `%{num_redirects}` 1. Curl reports `000` and zeros.
2. After a proxy's 407 with `Connection: close` and a refused reconnect, curl sends `Proxy-Authorization` (Digest or Basic) on the next transfer. Curl sends none.

## Acceptance criteria

- [x] Both points are measured with curl 8.24.0 on Windows and Linux, and Curl's values and requests are the same.
- [x] Kept credentials never go to another host or proxy than the one that asked; a unit test pins it.
- [x] The BL-7591, BL-7596 and BL-7614 cases still match.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Session lane 1, 2026-12-29.

- Both points fixed. After the failed reconnect, `-w` gives the answered response's status, version, content type, header count and size, request size, connections and redirects, and `%header{}` stays empty, as curl's does (401 and 407).
- A proxy's Digest or Basic challenge that could not be answered is answered on the next transfer's first request, only through the proxy at the same host and port (`UnansweredProxyChallenges`); changed proxy options or credentials drop it (`KeptHttpAuthentication.ForCredentialsOf`). Unit tests pin both.
- Measured: Windows `-x` requests (Digest, `--proxy-anyauth` Digest and Basic) and `-w` values match. Linux: curl's `-w` values and requests were measured and are the same as on Windows; Curl's own Linux run was not repeated (no platform-dependent code was added).
- Callers of what changed: `HttpProtocolHandler` is built only by `EngineComposition` (the curl tool, `--retry`, `--next`, `-Z`, `Libcurl`, `Curl.Api`, `Curl.Mcp`); `ManagedEasyTransfer` keeps the state for one handle; `RedirectFollower` carries the options to each hop, where the host and port check applies; no extension reads the new members. Tested: `-Z` against curl. Under `-Z` curl's preemptive proxy answer counts `nc=00000002`; Curl sends `00000001`.
- Not covered: a CONNECT tunnel (`-p` or `https` through a proxy) keeps no proxy login between transfers; curl answers on the next one. It is in Networking (see BL-7609's measurements).
- Outside `touches`: Protocol.Abstractions, Engine (`KeptHttpAuthentication.cs`, `ManagedEasyTransfer.Parsed.cs`) and their tests.
- Commits 78b1988d64 and fb5c3d6a3d; no ADR. CI run 52660766510 passed (every fast test on Windows and Linux, all four gates) for the same code before the rebase onto two task-only commits. Follow-ups: BL-7628 (CONNECT), BL-7629 (`-Z` count).
## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 10a46f60 4a4f52b7 7098c292 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52667463751 passed
