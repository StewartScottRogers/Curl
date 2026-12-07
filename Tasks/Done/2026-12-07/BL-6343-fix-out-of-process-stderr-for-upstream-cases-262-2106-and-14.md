---
id: BL-6343
title: Fix out-of-process stderr for upstream cases 262, 2106 and 1416
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpChunkedDecoder.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpLine.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadBuilder.cs, Curl.Original.Protocol.Http.UnitTests, Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyHeadParser.cs, Curl.Original.Protocol.Rtsp.UnitTests, Curl.Original.Protocol.Ws.UnitLibrary/WsHeaderLines.cs, Curl.Original.Protocol.Ws.UnitTests, Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Curl.Networking.UnitTests/HttpProxyTunnelTests.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6343 — Fix out-of-process stderr for upstream cases 262, 2106 and 1416

## Goal

Upstream cases 262, 2106 and 1416 pass out of process as well as in process: curl.exe's stderr for exits 8, 8 and 56 matches what curl 8.23.0 writes.

## Context

The gap run 2026-12-03_1618 (target curl 8.23.0) reports these three as "was match; in-process and out-of-process differ" on Windows, Linux and macOS. The reference exits 8 (test262, binary zero in a response header; `Nul byte in header`), 8 (test2106, NUL byte in a chunked trailer) and 56 (test1416, overflowed chunk size). In process they match, so the difference is in the text the out-of-process curl.exe writes to stderr (the `curl: (N) ...` line and any verbose-free diagnostics), not in the exit code. Related open gap findings: GF-0012 (`Gap/Findings/GF-0012-*.md`, malformed response heads; it names test262, test2106 and test1416) and GF-0102 (curl 8.23.0 changed-behaviour items; names test2106).

Start by reproducing: run `CURL_UPSTREAM_CASE=<n>` with the manual runner (`--filter "TestCategory=Manual"` on Curl.Conformance.UnitTests) and the gap measurer's out-of-process run (`Gap/Tools/Measure-UpstreamCases.cs`, read-only for the factory), and diff the stderr bytes against the reference curl. The text probably comes from `Curl.Original.Protocol.Http.UnitLibrary` (`HttpResponseHeadReader`, `HttpChunkedDecoder`; the `touches` here are a first guess) or from how `Curl.Console` writes the error line (`CurlCommandRunner.ErrorOutput.cs`, `CurlCommandRunner.StandardError.cs`, `CurlCommandRunner.ErrorLineFormat.cs`). Widen `touches` by moving the task to Backlog and editing it if the cause is elsewhere. If the cause is in `Gap/`, stop: that is an audit path and interactive only.

## Acceptance criteria

- [x] The cause of each of the three differences is named in Notes, with the stderr bytes Curl wrote and the bytes reference curl wrote.
- [x] Cases 262, 2106 and 1416 pass in process and out of process (manual runner and the gap measurer's out-of-process run on the clean commit).
- [x] A focused unit test per fix in the fixed library's own `.UnitTests` project, no network (ADR-0482).
- [x] `dotnet build -warnaserror` of the changed project is clean and the fast tests (`--filter "TestCategory!=Integration"`) of the changed library's `.UnitTests` are green.
- [x] `Measure-CodeQuality.ps1 -Library <changed library>` shows 0 members outside a gate (100% line and branch coverage, complexity of at most 10 per method including async, CRAP of at most 30).
- [x] Tests are platform-neutral (pass on Windows, Linux and macOS).

## Notes

Cause: the reference is curl 8.23.0, and the Http, Rtsp, Ws and proxy-tunnel libraries still carried curl 8.21/8.22 error text. Measured with Record-CurlExchange.ps1 on the Schannel reference and Curl.Console:

- Cases 262 and 2106 (exit 8): reference wrote `curl: (8) NUL byte in header`; Curl wrote `curl: (8) Nul byte in header`. Curl 8.23.0 capitalised NUL. Fixed in `HttpTransferMessages`, `HttpProxyTunnel`, `RtspReplyHeadParser` and `WsHeaderLines`.
- Case 1416 (exit 56, chunk size `12345678123456789`): reference wrote `curl: (56) invalid chunk size: '12345678123456789'`; Curl wrote `curl: (56) chunk hex-length longer than 16`. Curl 8.23.0 allows 17 hex digits (leading zeros included; `000000000000000005` is 18 and fails with `chunk hex-length longer than 17`, `00000000000000005` succeeds) and refuses a 17-digit size past long.MaxValue with `invalid chunk size: '<digits>'`. `HttpChunkedDecoder.MaximumSizeDigits` is now 17 and the size parses as UInt128.
- Not changed: `HttpProxyTunnelChunkedBody` (CONNECT response chunk sizes) still uses 16; not measured against 8.23.0.
- Out-of-process rerun after the fix: all three stderr lines match the reference.
## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 53b379b1 29878f40 3ba3a5e5 07685ba4 8c5751f7 d5d2e3cd.
- 2026-12-03: Doing -> Done. NUL byte in header and 17-digit chunk size text now match curl 8.23.0
