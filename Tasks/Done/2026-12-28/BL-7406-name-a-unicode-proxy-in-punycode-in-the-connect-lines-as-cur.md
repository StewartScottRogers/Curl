---
id: BL-7406
title: Name a Unicode proxy in Punycode in the connect lines as curl does under a UTF-8 locale
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrl.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ProxyEndpoint.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/CurlUrlToIdnHostTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ProxyEndpointTests.cs, Transfer/Core/Curl.Core.UnitLibrary/ProxySelector.cs, Transfer/Core/Curl.Core.UnitTests/ProxySelectorUnicodeProxyNameTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Proxy.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-28
---
# BL-7406 — Name a Unicode proxy in Punycode in the connect lines as curl does under a UTF-8 locale

## Goal

Under a UTF-8 locale off Windows, `-v` and the connect failure name a Unicode proxy in Punycode, as curl 8.24.0 does.

## Context

Measured by session lane 2 on 2026-12-26 (BL-7387): curl 8.24.0 built from its release source on Debian, `LANG=C.UTF-8`, `-x http://bücher.example:18111`, writes `Failed to connect to xn--bcher-kva.example:18111 over proxy xn--bcher-kva.example` and resolves that name; Curl for linux-x64 writes `bücher.example` in both places. Seen in the same runs: Curl writes `connect to 127.0.0.1 port 18111 from 0.0.0.0 port 0 failed` where curl names the local address and port.

## Acceptance criteria

- [x] Under a UTF-8 locale off Windows the `-v` lines and exit 7 message name the proxy as curl 8.24.0 does, pinned by a unit test.

## Notes

- Done in de70bb68d8, session lane 6, 2026-12-28.
- Cause: the proxy kept the name as typed. It now carries the Punycode name, so that name is resolved and stands in every connect line and failure; `--preproxy` too.
- Curl's `-v` lines and exit codes for 13 proxy command lines in a UTF-8 locale equal curl 8.24.0's on Linux, but for `%{proxy_used}` over TFTP (filed separately). On Windows they equal those of the Schannel build of curl 8.24.0, the reference of ADR-1641, in proxy variables too. The official MinGW build reads arguments in the ANSI code page and exits 3; it is not the reference.
- A name IDNA cannot convert (`b℀é.example`) is refused with exit 3 on every platform, as on Linux. Curl used to end with exit 2 and an exception's text. The Windows builds never see that name whole, as their arguments are ANSI.
- The other remark in Context is no longer so: Curl names the local address and port on Linux, and curl itself writes `0.0.0.0` on Windows.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52273091222), before the last rebase; the build and the tests of the changed areas passed on Windows after it.

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e95f0a4a.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
