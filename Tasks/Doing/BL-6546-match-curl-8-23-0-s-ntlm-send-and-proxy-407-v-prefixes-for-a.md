---
id: BL-6546
title: Match curl 8.23.0's NTLM send and proxy 407 -v prefixes for a held upload abandoned for an auth retry
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6534]
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HeldBodyAuthRetryVerboseTests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6546 — Match curl 8.23.0's NTLM send and proxy 407 -v prefixes for a held upload abandoned for an auth retry

## Goal

For an `--anyauth` upload held for `100 Continue` and abandoned for an auth retry, Curl's `-v` close line carries the same prefix as curl 8.23.0 for an NTLM-only 401 and for a 407 proxy challenge.

## Context

BL-6534 (2026-12-07) measured and matched the `NEGOTIATE send, ` prefix (`OngoingAuthPrefixOf` in `HttpProtocolHandler.UploadReports.cs`), but could not measure an NTLM-only 401 (the NTLM handshake hung the `Record-CurlExchange.ps1` loopback mock) or a 407 Negotiate/NTLM proxy challenge, so neither has a prefix. curl's `http_perhapsrewind` writes `NTLM send, ` (spelled as in its source) for an ongoing NTLM exchange and uses the proxy's auth state for a 407. Extend `Record-CurlExchange.ps1` if it cannot hold an NTLM type-2 exchange, rather than writing a new server.

## Acceptance criteria

- [ ] System32 curl 8.23.0's line is measured for an NTLM-only 401 and for a 407 offering Negotiate and NTLM, and recorded in Notes; where a measurement is impossible, Notes cite the curl 8.23.0 `lib/http.c` lines instead.
- [ ] Curl writes the same prefix in each measured case, pinned by new tests in `HeldBodyAuthRetryVerboseTests.cs`.
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the HTTP tests, and `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` lists no failing member.

## Notes
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 02850de8 86cbabc2 b3e3210a d790a8d1.
