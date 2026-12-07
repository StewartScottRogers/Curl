---
id: BL-6534
title: Match curl 8.23.0's -v lines for an auth retry that gives up a held Expect body: no 'Need to rewind' after a closing 401, and the 'NEGOTIATE send, ' prefix
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HeldBodyAuthRetryVerboseTests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6534 â€” Match curl 8.23.0's -v lines for an auth retry that gives up a held Expect body: no 'Need to rewind' after a closing 401, and the 'NEGOTIATE send, ' prefix

## Goal

Curl's `-v` lines match curl 8.23.0's in two cases BL-6481 left: a closing 401 that answers a body held for `100 Continue`, and a `--anyauth` 401 offering Negotiate that gives up such a body.

## Context

Found while fixing BL-6481 (fitness finding STD-328). Measured with `Record-CurlExchange.ps1 -Curl C:\Windows\System32\curl.exe -RespondAfterBodyBytes 0 -Connections 2`, `-u u:p --anyauth --data-binary @big.bin` (2,000,000 bytes, so curl adds `Expect: 100-continue`), second connection answering `200`:

1. First response `HTTP/1.1 401`, `WWW-Authenticate: Basic realm="x"`, `Connection: close`, `Content-Length: 0`. curl 8.23.0 writes no `Need to rewind upload for next request` line: only the headers, `< `, `* shutting down connection #0`. Curl writes `* Need to rewind upload for next request` after the last header (`ReportAuthRetryRewind` in `HttpProtocolHandler.AuthReports.cs`). Exit code, connects and upload size already match. The HTTP/1.0 tests in `HttpProtocolHandlerTests.Authentication.cs` (BL-2337: an unseekable stdin body of unknown length) expect the line, so find out what makes curl print it (its `Curl_req_needs_rewind`, true once the client reader has read body bytes) before changing it. Do not break those measured cases.
2. First response `WWW-Authenticate: Negotiate` on a keep-alive 401. curl 8.23.0 writes `* NEGOTIATE send, close instead of sending 2000000 more bytes`. That is `http_perhapsrewind`'s `ongoing_auth` prefix, and NTLM's is `NTML send, `. Curl writes the line without the prefix (`ReportHeldUploadAbandonedForAuthRetry` in `HttpProtocolHandler.UploadReports.cs`).

## Acceptance criteria

- [x] With the closing 401 above, Curl's `-v` output matches curl 8.23.0's line for line (ports aside), and the HTTP/1.0 rewind tests in `HttpProtocolHandlerTests.Authentication.cs` still pass.
- [x] With the Negotiate 401 above, Curl writes `* NEGOTIATE send, close instead of sending 2000000 more bytes`, pinned by a unit test in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HeldBodyAuthRetryVerboseTests.cs`.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

**Cause.** Two lines in `Curl.Original.Protocol.Http.UnitLibrary` differed from curl 8.23.0 for an auth retry that gives up a body held for `100 Continue`:
- `ReportAuthRetryRewind` (`HttpProtocolHandler.AuthReports.cs`) skipped `Need to rewind upload for next request` only when the 401 left the connection open, so a closing 401 (`Connection: close`) still wrote it. curl has read no body byte of a held file body and has nothing to rewind.
- `ReportHeldUploadAbandonedForAuthRetry` (`HttpProtocolHandler.UploadReports.cs`) wrote `close instead of sending N more bytes` without curl's `http_perhapsrewind` prefix.

**Fix.**
- `AbandonsHeldUpload` now also treats a held body of known length as given up when the 401 closes its connection, so no rewind line is written. A held body of unknown length behind a closing 401 keeps the line, because the measured BL-2337 cases (unseekable stdin, HTTP/1.0) expect it; those tests are unchanged and pass.
- `OngoingAuthPrefixOf` writes `NEGOTIATE send, ` before the close line for a 401 when Negotiate is allowed and offered. `ReportHeldUploadAbandonedForAuthRetry` takes the response head for it.

**Measured** (curl 8.23.0, `Record-CurlExchange.ps1 -RespondAfterBodyBytes 0 -Connections 2`, `-v -u u:p --anyauth --data-binary @big.bin`, 2,000,000 bytes, second connection `200`), and the fixed Curl (`Curl.Console` Debug `curl.exe`) gave the same lines:
- Closing 401 (Basic): headers, `< `, `* shutting down connection #0`; no rewind line. Also the same with `-H "Transfer-Encoding: chunked"`.
- 401 `Negotiate`: `* NEGOTIATE send, close instead of sending 2000000 more bytes` after the last header, before `< `.
- 401 `Basic` plus `Negotiate`, and `NTLM` plus `Negotiate`: the same `NEGOTIATE send, ` line (Negotiate is picked over both).
- 401 `Digest` plus `NTLM`: `close instead of sending 2000000 more bytes` with no prefix (Digest picked).

**Not measured.** The `NTML send, ` prefix for an NTLM-only 401: its handshake hung the loopback mock, so I did not add it. A 407 never gets a prefix here, since I did not measure a Negotiate or NTLM proxy challenge. Linux and macOS were not run; the tests are platform-neutral and use no sockets.

**Tests.** `HeldBodyAuthRetryVerboseTests` (4): Negotiate prefix, Basic+Negotiate prefix, Basic with no prefix, and the closing 401 with no rewind line. The two BL-2337 HTTP/1.0 rewind tests still pass.

**Results (Windows).** `dotnet build Curl.slnx -warnaserror` clean. Http UnitTests fast: 3070 passed, 0 failed. Conformance UnitTests fast: 4531 passed, 0 failed. `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary`: 0 failing members.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 5684693e a8ed4aeb efc6e1b7.
- 2026-12-07: Doing -> Done. Closing-401 rewind line and NEGOTIATE send prefix now match curl 8.23.0
