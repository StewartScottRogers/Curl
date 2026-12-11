---
id: BL-6727
title: Fix CI failure: bring five Core, Http, Imap, Telnet and Ws members back inside the quality gates
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Transfer/Core/Curl.Core.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6727 — Fix CI failure: bring five Core, Http, Imap, Telnet and Ws members back inside the quality gates

## Goal

Bring the five members CI run 48792617872 (commit 421c1bfe20) reported outside the quality gates back inside them, without changing behaviour.

## Context

From BL-6711, BL-6712, BL-6713, BL-6714 and BL-6697: RedirectChain.WithFollowedResponse, ImapProtocolHandler.ReportConnectionEnd and TelnetProtocolHandler.WithCurlsSizes at complexity 12; Http2StreamConnection.ReadBufferedFramesAfterResponseEndAsync at complexity 12 and branch 91.67%; WsProtocolHandler.ReceiveFailureAfterDeliveringAsync with line 736 uncovered. CodeMetricsConfig.txt is not touched.

## Acceptance criteria

- [x] The three complexity-12 members are split into named helpers, each at complexity 10 or less as measured from the coverage report.
- [x] Http2StreamConnection.ReadBufferedFramesAfterResponseEndAsync is at 100% line and branch and complexity 10 or less, with a test for the NO_ERROR reset after the response ended.
- [x] WsProtocolHandler.ReceiveFailureAfterDeliveringAsync is at 100% line coverage.
- [x] The Core, Http, Imap, Telnet and Ws UnitTests build with warnings as errors and pass on the fast filter.

## Notes

Measured from Cobertura (Code Coverage collector, fast tests): RedirectChain.WithFollowedResponse line 1, branch 1, complexity 8 (new ReportReceivedItsOwnResponse 4); ImapProtocolHandler.ReportConnectionEnd 1/1/6 (new ConnectionEndLine 1/1/6); TelnetProtocolHandler.WithCurlsSizes 1/1/8 (new DownloadSizeCurlReports and UploadSizeCurlReports 1/1/2); Http2StreamConnection ReadBufferedFramesAfterResponseEndAsync MoveNext 1/1/4 (new CanReadBufferedFramesAfterResponseEnd 1/1/8); Ws ReceiveFailureAfterDeliveringAsync line 1, branch 1, complexity 1. The uncovered Http branch was NO_ERROR: Http2Connection ignores a NO_ERROR reset once the peer ended the stream, so only an unwanted body (-I) that ends the response without END_STREAM reaches it; FitnessStd459Tests covers that. Ws line 736 was the compiler's exit from the try, which nothing reaches because a failed read ahead always rethrows while draining; the try body is now one line. Test projects pass: Core 2137, Http 3203, Imap 632, Telnet 311, Ws 438 passed.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: f0d1133e 224ad772 58d89649 ded9369a.
- 2026-12-11: Doing -> Done. Five members back inside the quality gates
