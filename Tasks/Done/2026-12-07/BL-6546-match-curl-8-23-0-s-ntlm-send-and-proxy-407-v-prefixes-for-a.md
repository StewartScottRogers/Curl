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
completed: 2026-12-07
---
# BL-6546 — Match curl 8.23.0's NTLM send and proxy 407 -v prefixes for a held upload abandoned for an auth retry

## Goal

For an `--anyauth` upload held for `100 Continue` and abandoned for an auth retry, Curl's `-v` close line carries the same prefix as curl 8.23.0 for an NTLM-only 401 and for a 407 proxy challenge.

## Context

BL-6534 (2026-12-07) measured and matched the `NEGOTIATE send, ` prefix (`OngoingAuthPrefixOf` in `HttpProtocolHandler.UploadReports.cs`), but could not measure an NTLM-only 401 (the NTLM handshake hung the `Record-CurlExchange.ps1` loopback mock) or a 407 Negotiate/NTLM proxy challenge, so neither has a prefix. curl's `http_perhapsrewind` writes `NTLM send, ` (spelled as in its source) for an ongoing NTLM exchange and uses the proxy's auth state for a 407. Extend `Record-CurlExchange.ps1` if it cannot hold an NTLM type-2 exchange, rather than writing a new server.

## Acceptance criteria

- [x] System32 curl 8.23.0's line is measured for an NTLM-only 401 and for a 407 offering Negotiate and NTLM, and recorded in Notes; where a measurement is impossible, Notes cite the curl 8.23.0 `lib/http.c` lines instead.
- [x] Curl writes the same prefix in each measured case, pinned by new tests in `HeldBodyAuthRetryVerboseTests.cs`.
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the HTTP tests, and `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` lists no failing member.

## Notes

**Cause.** `OngoingAuthPrefixOf` (`HttpProtocolHandler.UploadReports.cs`) gave `NEGOTIATE send, ` for a 401 only, and never `NTLM send, `, so a 407 and an NTLM challenge wrote the close line bare.

**Fix.** It now reads the schemes allowed and offered for the response's own status (the origin's for a 401, `ProxyAuthRequest` and `ProxyAuthSchemesOffered` for a 407) and returns `NEGOTIATE send, ` when Negotiate is among them, else `NTLM send, ` when NTLM is, else nothing: curl's pick order, `http_perhapsrewind`. The task's `NTML` is the older spelling; curl 8.23.0 `lib/http.c` line 435 spells it `NTLM`.

**Measured** (System32 curl 8.23.0 Schannel, `Record-CurlExchange.ps1 -RespondAfterBodyBytes 0 -Connections 2`, `-v --anyauth --data-binary @big.bin`, 2,000,000 bytes, second connection `200`; the recorder works when given `-Port` and the URL, the earlier hang was not reproduced):
- 407 `Proxy-Authenticate: Negotiate` plus `NTLM` (`-x ... -U u:p --proxy-anyauth`), and 407 Negotiate alone: `* NEGOTIATE send, close instead of sending 2000000 more bytes` after the last header, before `< `. Fixed Curl gives the same line.
- 407 `Basic`: `* close instead of sending 2000000 more bytes`, no prefix. Curl gives the same.
- 401 `NTLM` plus `Negotiate`: the `NEGOTIATE send, ` line (already matched, BL-6534).
- 401 `NTLM` only, 401 `NTLM` with `Connection: close`, and 407 `NTLM` only: curl 8.23.0 writes no `NTLM send, ` line and does not retry (`HTTP error before end of send, stop sending`, `abort upload`, exit 0). The System32 curl is built without NTLM (`curl -V` lists no `NTLM` feature; `--ntlm` exits 2 "the installed libcurl version does not support this"), so the NTLM branch cannot run in it. For these Notes cite curl 8.23.0 `lib/http.c` lines 432 to 443 and 459 to 469 (`ongoing_auth = "NTLM"`, then `"%s%sclose instead of sending ..."` with `" send, "`), which give `NTLM send, close instead of sending N more bytes` for a picked NTLM when no NTLM exchange has begun. Curl, which implements NTLM, writes that line.

**Not measured.** The `NTLM send, ` line against a real NTLM-capable curl (the WinGet curl 8.18.0 has NTLM but is not the targeted version, and was not run); Linux and macOS (the tests are platform-neutral and use no sockets). Separate and pre-existing: an NTLM-only 401 or 407 makes Curl retry with NTLM where this Windows curl, lacking NTLM, does not; and for a Negotiate 407 Curl writes `InitializeSecurityContext failed` among the headers where curl writes it after `Issue another request`. Neither is touched here.

**Tests.** `HeldBodyAuthRetryVerboseTests` gains five: NTLM 401 (`NTLM send, `), NTLM plus Negotiate 401 (Negotiate wins), 407 Negotiate plus NTLM (Negotiate), 407 NTLM (`NTLM send, `) and 407 Basic (no prefix).
**Results (Windows).** `dotnet build Curl.slnx -warnaserror` clean. Http UnitTests fast: 3091 passed, 0 failed. `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary`: 100% line, 100% branch, 0 failing members (a first measure listed `OngoingAuthPrefixOf` for an unreachable switch arm; simplified).
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 02850de8 86cbabc2 b3e3210a d790a8d1.
- 2026-12-07: Doing -> Done. NTLM and proxy 407 send prefixes match curl 8.23.0 source and measured Negotiate/Basic
