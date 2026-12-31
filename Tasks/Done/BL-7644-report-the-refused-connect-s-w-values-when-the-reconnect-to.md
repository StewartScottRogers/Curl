---
id: BL-7644
title: Report the refused CONNECT's -w values when the reconnect to answer a proxy's 407 fails
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorTests.ProxyReconnectRefused.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectResult.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ConnectResultConnectReplyTests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7644 — Report the refused CONNECT's -w values when the reconnect to answer a proxy's 407 fails

## Goal

When the reconnect to answer a CONNECT proxy's 407 is refused, `-w` prints curl 8.24.0's `http_connect`, `size_header` and `num_connects`.

## Context

Measured in BL-7628 on Windows: `-p --proxy-digest -U u:p -x <proxy> -w '%{http_connect} %{num_connects} %{size_header}' http://h.invalid/`, the 407 (`Connection: close`, 118 bytes) then the reconnect refused: curl prints `407 1 118`, Curl `000 0 0`; the same with `--proxy-anyauth` and Basic. BL-7641 changes the same failure for `--retry`; check it first.

## Acceptance criteria

- [x] Curl prints curl 8.24.0's three values for that exchange, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
## Notes

Session lane 3, 2026-12-30. Fixed in b803194995. No ADR (2050 not used).

It reproduced after BL-7641. Cause: when the re-dial failed, `TcpConnector` returned the dial's own result, which held nothing of the 407 or of the
connection it came on, and `NumberedConnectFailure` dropped both for a refused dial. Curl printed `000 0 0`.

Measured with curl 8.24.0 on Windows with Digest, `--proxy-anyauth` Basic, `https` and `ftp -p`; Curl built here now matches each in
`http_code`, `http_connect`, `num_connects`, `size_header` and `num_headers`. Tests: `TcpConnectorTests.ProxyReconnectRefused.cs` and
`ConnectResultConnectReplyTests.cs`. All four gates: CI run 52799682607.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 068dc51a c271975f.
- 2026-12-30: Doing -> Done. CI run 52799682607 passed
