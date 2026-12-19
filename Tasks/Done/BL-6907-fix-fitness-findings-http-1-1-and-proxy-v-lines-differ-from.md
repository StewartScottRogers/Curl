---
id: BL-6907
title: Fix fitness findings: HTTP/1.1 and proxy -v lines differ from curl 8.24.0 (STD-487, 488, 492, 494)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.HeadExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpLine.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.OpenedConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnelOptions.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6907 - Fix fitness findings: HTTP/1.1 and proxy -v lines differ from curl 8.24.0 (STD-487, 488, 492, 494)

## Goal

Findings STD-487, STD-488, STD-492, STD-494 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-487: `-v` still prints `* using HTTP/1.x`; curl 8.24.0 no longer prints it

- **Severity:** Low · **Confidence:** Confirmed (found independently by two reviewers) · **Area:** HTTP/HTTPS `-v` · **Platform:** Windows, Linux
- **Server:** any HTTP/1.x server; `openssl s_server -www` for HTTPS.
- **Repro:** `curl -sv -o /dev/null http://127.0.0.1:P/`, `curl -sv -o /dev/null -k https://localhost:P/` (also `--http1.1`, and through `-x http://127.0.0.1:PX`).
- **Expected (official curl 8.24.0 Windows, byo-curl and curlimages 8.24.0):** no `* using HTTP/1.x` line. curl 8.23.0 and 8.18 still print it after `* Established connection…`; 8.24.0 dropped it.
- **Actual:** `* using HTTP/1.x` after `* Established connection to …` on every new HTTP/1 connection, origin and proxy, including the Negotiate and DoH paths.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.HeadExchange.cs`, `ReportProtocolChosen` (`HttpConnectionInfoLines.UsingHttp1`), and `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.OpenedConnection.cs`. The `using HTTP/2` and `using HTTP/3` lines were not checked.
- **Acceptance check:** neither repro's `-v` output has a `using HTTP/1.x` line, on Windows and Linux.

### STD-488: HTTP/1.1 `-v` lacks three lines curl 8.24.0 writes: `Invalid header termination`, `Failed to connect … Timeout was reached`, and a different HTTP/0.9 refusal tail

- **Severity:** Low · **Confidence:** Confirmed (a and b on both platforms, c on Windows) · **Area:** HTTP/1.1 `-v` · **Platform:** Windows, Linux
- **Server / repro:**
  - (a) a mock answering `HTTP/1.1 200 OK\r\n\rX-Bad: 1\r\nContent-Length: 2\r\n\r\nok` (also `HTTP/1.1 200 OK\r\nX-A: 1\r\n\r\r\nContent-Length: 2\r\n\r\nok`): `curl -sv -o o http://127.0.0.1:P/raw`
  - (b) `curl -sv --connect-timeout 1 http://10.255.255.1/` (an unroutable address)
  - (c) a mock answering only the bytes `hello world`: `curl -sv -o o http://127.0.0.1:P/raw`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** (a) `* Invalid header termination` just before `* closing connection #0` (exit 8). (b) `* Connection timeout after N ms`, `* Failed to connect to 10.255.255.1:80 after N ms: Timeout was reached`, `* closing connection #0`. (c) `< hello worldclosing connection #0`.
- **Actual:** (a) the line is missing. (b) the `Failed to connect…` line is missing. (c) `< hello worldReceived HTTP/0.9 when not allowed` then `* closing connection #0`. Exit codes and final messages match.
- **Likely location:** `HttpTransferMessages.InvalidHeaderTermination` is not written as an info line (`HttpLine.cs`, the `HttpTransferException` info lines); the connect-timeout path of `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector`; the HTTP/0.9 refusal in `HttpResponseHeadReader`.
- **Acceptance check:** each repro's `-v` tail equals the curl 8.24.0 text above.

### STD-492: Linux `-v` writes `* allocate connect buffer` before a CONNECT; curl 8.24.0 does not

- **Severity:** Low · **Confidence:** Confirmed (byo-curl and curlimages 8.24.0 print none; WSL curl 8.18 prints it, so this changed upstream) · **Area:** HTTP proxy `-v` · **Platform:** Linux
- **Repro:** `curl -sv -p -x http://127.0.0.1:PX http://h.example/ -o /dev/null 2>&1 | grep -c "allocate connect buffer"` (any CONNECT proxy).
- **Expected (curl 8.24.0):** `0`.
- **Actual:** `1`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnelOptions.cs` (`MatchesSchannelBuild` defaults to OpenSSL-8.18 behaviour off Windows) and `ConnectTunnelVerboseLines.AllocateConnectBuffer`.
- **Acceptance check:** the repro prints `0` on Linux.

### STD-494: Windows: a CONNECT resent on a connection the proxy closed after a 407 without a body length gives the wrong message

- **Severity:** Low · **Confidence:** Confirmed (Windows ×3; Linux matches) · **Area:** HTTP proxy CONNECT · **Platform:** Windows
- **Server:** a mock proxy answering the first CONNECT with `HTTP/1.1 407 Proxy Auth\r\nProxy-Authenticate: Basic realm="p"\r\n\r\nclosebody`, then closing.
- **Repro:** `curl -sS -p -x http://127.0.0.1:PX --proxy-anyauth -U u:p http://c407.example/echo`
- **Expected (official curl 8.24.0 Windows):** `curl: (56) Proxy CONNECT aborted` (also the last `-v` line).
- **Actual:** `curl: (56) Recv failure: Connection was aborted`.
- **Likely location:** `ConnectTunnelVerboseLines.ReportReplyFailure` and the `HttpProxyTunnel` reply reader (`Transfer/Networking/Curl.Networking.UnitLibrary/`): a reset or abort while reading the reply's first byte should map to `Proxy CONNECT aborted`, as it already does on Linux.
- **Acceptance check:** on Windows the repro prints `curl: (56) Proxy CONNECT aborted`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-487's acceptance check holds on the platforms it names.
- [x] STD-488's acceptance check holds on the platforms it names.
- [x] STD-492's acceptance check holds on the platforms it names.
- [x] STD-494's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Measured with curlimages/curl:8.24.0 against loopback mocks: no `using HTTP/1.x` line anywhere (WS upgrade, DoH included); `* Invalid header termination` before `closing connection #0`; connect timeout writes `Connection timeout after N ms` then `Failed to connect to <names> after N ms: Timeout was reached` (none with `-m`); HTTP/0.9 refusal writes `Received HTTP/0.9 when not allowed` once; no `allocate connect buffer` with `-p`; a CONNECT resent after a 407 on a closed connection gives `Proxy CONNECT aborted`, exit 56. The same cases run through the rebuilt curl.exe gave the same lines (HTTP/0.9 cut-off tail `< hello worldclosing connection #0`). ADR-1668. Multi-state trace now ends its connect groups at the request when no `using HTTP/` line comes.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: e1273469 60ad743e 4f24a339 048ef2aa be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. STD-487/488/492/494 fixed to curl 8.24.0's measured lines; ADR-1668; gates green
