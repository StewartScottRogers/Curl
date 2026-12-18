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
completed: 2026-12-16
---
# BL-6799 — Proxy Digest authentication is sent beside a --proxy-header Proxy-Authorization, as curl 8.24.0

## Goal

Proxy Digest authentication still sends its `Proxy-Authorization: Digest ...` header when `--proxy-header "Proxy-Authorization: ..."` is given, beside the custom one, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Measured 2026-12-16 (`-x http://127.0.0.1:P --proxy-digest -U u:p --proxy-header "Proxy-Authorization: C" http://example.invalid/`, first answer 407 with a Digest challenge): curl 8.24.0 sends on the second request both `Proxy-Authorization: Digest username=...` and the custom `Proxy-Authorization: C`; Curl sends only the custom one (no Digest answer). With `-H` instead of `--proxy-header`, with CONNECT, and for Basic (only Basic and Negotiate are suppressed by a custom header in `Curl_http_output_auth`), Curl and curl agree. Upstream calls `Curl_output_digest` with no custom-header check. Look in `HttpProtocolHandler.AuthorizationRetry.cs`.

## Acceptance criteria

- [x] The measured request pair is reproduced byte for byte apart from cnonce and response.
- [x] Basic with a custom `--proxy-header Proxy-Authorization` still sends only the custom header.
- [x] A focused unit test in Curl.Original.Protocol.Http.UnitTests pins it.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Fixed in `HttpRequestHeadFormatter.AppendProxyAuthorization` (the rule lives in the head formatter, not in `HttpProtocolHandler.AuthorizationRetry.cs`): a Digest `Proxy-Authorization` value is written beside a `--proxy-header` one, Digest first, as libcurl 8.24.0's `output_auth_headers` checks `Curl_checkProxyheaders` for Basic and Negotiate only. Basic is still left out when `--proxy-header` names it; `-H` unchanged. NTLM not measured and left as it was. Pinned by `Cgr082Tests.Format_ProxyHeaderNamesProxyAuthorizationAndDigestAnswers_SendsBothDigestFirst`. Http.UnitTests 3216 passed; Conformance.UnitTests 4495 passed. Measure-CodeQuality (measured from Curl.Original.Protocol.Http.UnitTests only): AppendProxyAuthorization is not listed; Format shows branch 90% from that project alone, complexity 10. No ratchet case found.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: a808169c 000c0348 4afc6799 5f6ca825.
- 2026-12-16: Doing -> Done. Digest proxy answer sent beside --proxy-header Proxy-Authorization
