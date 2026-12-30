---
id: BL-7604
title: Write the three remaining HTTP/2 record lines of -v on Linux as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AttemptFailures.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferException.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Fakes/RecordingTransferEvents.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2PriorKnowledgeEarlyAnswerTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IReceiveFailureVerboseLines.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/TlsReceiveResetException.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TlsReceiveResetExceptionTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/HandBuiltTlsConnectionReceiveFailureLinesTests.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7604 — Write the three remaining HTTP/2 record lines of -v on Linux as curl does

## Goal

Over HTTP/2 with the OpenSSL build, Curl's `[5 bytes data]` lines under `-v` have curl 8.24.0's direction, number and place.

## Context

Left over from BL-7597, whose Notes hold the measurements; exit codes, output bytes and all other `-v` lines match.

1. After the response head curl writes `}` and Curl `{`, also on a clean close.
2. After a reset curl writes a `}` line before `Send failure`; Curl writes it last, after `curl: (56)`.
3. After a close Curl writes one `{` line too many before `Failed receiving HTTP2 data`.

## Acceptance criteria

- [x] The three cases are measured again with curl 8.24.0's OpenSSL build on Linux. Curl's lines are the same in cases 2 and 3; what is left of case 1 is named in Notes.
- [x] The BL-7597 cases still match on Windows and Linux.
- [x] Unit tests pin each line.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Fixed in part by session lane 3 on 2026-12-29 in b5e7c30b48. GitHub's whole CI run 52654762217 passed, quality gates included.

- Measured with curl 8.24.0 and OpenSSL 3.5.10 on Linux, 17 ways to end a connection, HTTP/1.1 and HTTP/2, TLS 1.2 and 1.3.
- Case 2 is fixed: the record's header comes before `Send failure`, 30 bytes long under TLS 1.3 and 37 under TLS 1.2. The stray last line was the GOAWAY Curl tried to send to a peer that had reset; it is not sent any more.
- Case 3 no longer occurs: after a close the lines are the same, already before this change.
- Case 1 is not changed (decided on 2026-12-29: no frame is delayed for one trace character). The direction of the line after `Request completely sent off` depends on timing in curl itself (4 of 10 runs one way, 6 the other). Only when the SETTINGS and the response head come in one TLS record does curl always write `}`: it acknowledges the SETTINGS after showing the head. Curl acknowledges before it. Matching that would delay a frame on the wire for one trace character.
- BL-7597's cases on Windows: 17 HTTP/2 cases through the native build print the same lines as before the change. On Linux nothing else changed.
- Other users of what changed: `MissingCloseNotifyException` implements the interface too and gives no header; HTTP/1.1 does not read it; the header is made only when a trace is asked for. With `-Z`, all streams of a reset connection end with it, so the GOAWAY is missed by none.
- Left, cosmetic: Curl writes one more `} [5 bytes data]` at the end of ordinary HTTPS transfers on Linux; after a GOAWAY with an error curl also says `HTTP/2 stream 1 reset by curl`; a close directly followed by a reset gives `Send failure: Broken pipe` in curl and `Unexpected TLS EOF` in Curl, exit 56 in both.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 173fdd23 cdd11225 011db2b0 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 1 reworded: one trace character that varies with timing in curl itself is left
- 2026-12-29: Backlog -> Doing. Criteria at claim: 7fc5ed69 cdd11225 011db2b0 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52657163384 passed
