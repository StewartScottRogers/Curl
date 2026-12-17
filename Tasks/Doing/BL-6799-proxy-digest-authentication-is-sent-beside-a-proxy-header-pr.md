---
id: BL-6799
title: Proxy Digest authentication is sent beside a --proxy-header Proxy-Authorization, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthorizationRetry.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6799 — Proxy Digest authentication is sent beside a --proxy-header Proxy-Authorization, as curl 8.24.0

## Goal

Proxy Digest authentication still sends its `Proxy-Authorization: Digest ...` header when `--proxy-header "Proxy-Authorization: ..."` is given, beside the custom one, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Measured 2026-12-16 (`-x http://127.0.0.1:P --proxy-digest -U u:p --proxy-header "Proxy-Authorization: C" http://example.invalid/`, first answer 407 with a Digest challenge): curl 8.24.0 sends on the second request both `Proxy-Authorization: Digest username=...` and the custom `Proxy-Authorization: C`; Curl sends only the custom one (no Digest answer). With `-H` instead of `--proxy-header`, with CONNECT, and for Basic (only Basic and Negotiate are suppressed by a custom header in `Curl_http_output_auth`), Curl and curl agree. Upstream calls `Curl_output_digest` with no custom-header check. Look in `HttpProtocolHandler.AuthorizationRetry.cs`.

## Acceptance criteria

- [ ] The measured request pair is reproduced byte for byte apart from cnonce and response.
- [ ] Basic with a custom `--proxy-header Proxy-Authorization` still sends only the custom header.
- [ ] A focused unit test in Curl.Original.Protocol.Http.UnitTests pins it.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: a808169c 000c0348 4afc6799 5f6ca825.
