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
completed:
---
# BL-6534 â€” Match curl 8.23.0's -v lines for an auth retry that gives up a held Expect body: no 'Need to rewind' after a closing 401, and the 'NEGOTIATE send, ' prefix

## Goal

Curl's `-v` lines match curl 8.23.0's in two cases BL-6481 left: a closing 401 that answers a body held for `100 Continue`, and a `--anyauth` 401 offering Negotiate that gives up such a body.

## Context

Found while fixing BL-6481 (fitness finding STD-328). Measured with `Record-CurlExchange.ps1 -Curl C:\Windows\System32\curl.exe -RespondAfterBodyBytes 0 -Connections 2`, `-u u:p --anyauth --data-binary @big.bin` (2,000,000 bytes, so curl adds `Expect: 100-continue`), second connection answering `200`:

1. First response `HTTP/1.1 401`, `WWW-Authenticate: Basic realm="x"`, `Connection: close`, `Content-Length: 0`. curl 8.23.0 writes no `Need to rewind upload for next request` line: only the headers, `< `, `* shutting down connection #0`. Curl writes `* Need to rewind upload for next request` after the last header (`ReportAuthRetryRewind` in `HttpProtocolHandler.AuthReports.cs`). Exit code, connects and upload size already match. The HTTP/1.0 tests in `HttpProtocolHandlerTests.Authentication.cs` (BL-2337: an unseekable stdin body of unknown length) expect the line, so find out what makes curl print it (its `Curl_req_needs_rewind`, true once the client reader has read body bytes) before changing it. Do not break those measured cases.
2. First response `WWW-Authenticate: Negotiate` on a keep-alive 401. curl 8.23.0 writes `* NEGOTIATE send, close instead of sending 2000000 more bytes`. That is `http_perhapsrewind`'s `ongoing_auth` prefix, and NTLM's is `NTML send, `. Curl writes the line without the prefix (`ReportHeldUploadAbandonedForAuthRetry` in `HttpProtocolHandler.UploadReports.cs`).

## Acceptance criteria

- [ ] With the closing 401 above, Curl's `-v` output matches curl 8.23.0's line for line (ports aside), and the HTTP/1.0 rewind tests in `HttpProtocolHandlerTests.Authentication.cs` still pass.
- [ ] With the Negotiate 401 above, Curl writes `* NEGOTIATE send, close instead of sending 2000000 more bytes`, pinned by a unit test in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HeldBodyAuthRetryVerboseTests.cs`.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 5684693e a8ed4aeb efc6e1b7.
