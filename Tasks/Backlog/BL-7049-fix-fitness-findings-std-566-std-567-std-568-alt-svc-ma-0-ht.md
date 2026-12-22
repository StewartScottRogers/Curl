---
id: BL-7049
title: Fix fitness findings STD-566, STD-567, STD-568: alt-svc ma=0, HTTP/3 through an HTTP/2 proxy, and HTTP/3 malformed streams
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/AltSvc/AltSvcCache.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7049 — Fix fitness findings STD-566, STD-567, STD-568: alt-svc ma=0, HTTP/3 through an HTTP/2 proxy, and HTTP/3 malformed streams

## Goal

Findings STD-566, STD-567, STD-568 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-566: An alt-svc entry with `ma=0` is stored and used

- **Severity / confidence:** Low / Confirmed. **Area:** alt-svc. **Platform:** Windows and Linux.
- **Set-up:** h2 server that sends `Alt-Svc: h3=":P2"; ma=0` on `/set`, with a working HTTP/3 server on P2.
- **Repro:** `curl -sSk --alt-svc as.txt https://localhost:P/set; curl -sSk --alt-svc as.txt -w "%{http_version}\n" https://localhost:P/ok` (run back to back)
- **Expected:** `as.txt` has no entry and the second run prints `2`. curl also removes an entry stored earlier.
- **Actual:** `as.txt` holds an `h3` entry that expires now. A second run within the same second prints `3`.
- **Likely source:** `Transfer/Core/Curl.Core.UnitLibrary/AltSvc/AltSvcCache.cs`, near `ExpiryAfter`.
- **Acceptance check:** after `ma=0`, `as.txt` has no entry for the host and the second run prints `2`.

### STD-567: `--http3` through an HTTP/2 proxy uses HTTP/1.1 CONNECT-UDP

- **Severity / confidence:** Low / Confirmed for the difference. The Linux exit 2 depends on how the proxy answers. **Area:** HTTP/3 through a proxy. **Platform:** Windows and Linux.
- **Set-up:** mock TLS proxy that offers h2, tunnels CONNECT, and answers any HTTP/1.1 request with `200 OK`, `Content-Length: 3`, then closes.
- **Repro:** `curl -sS -m 5 -k -x https://127.0.0.1:P --proxy-insecure --proxy-http2 --http3 -D head.txt https://127.0.0.1:P2/ok`
- **Expected:** curl sends an h2 extended CONNECT (`:protocol connect-udp`), falls back to a TCP tunnel, prints `ok` and exits 0.
- **Actual:** the port sends `GET https://127.0.0.1:P/.well-known/masque/udp/127.0.0.1/P2/ HTTP/1.1`.
  - Windows: `ok`, exit 0, but the proxy's HTTP/1.1 head is written to `head.txt`.
  - Linux, 4 of 4 runs: `curl: (2) Unable to write data to the transport connection: Broken pipe.`
- **Note:** ADR-0250, decision point 6, documents HTTP/1.1 here "until measured otherwise". It was measured on curl 8.22.0.
- **Likely source:** `TcpConnector.UdpTunnel.cs`.
- **Acceptance check:** the request to the proxy is an h2 extended CONNECT, and the repro exits 0 on Linux.

### STD-568: HTTP/3 malformed-stream results and connect texts differ (remainder of STD-501)

- **Severity / confidence:** Low / Confirmed. **Area:** HTTP/3. **Platform:** Windows and Linux.
- **Repro:** `curl -sSk -m 4 --http3-only -D head.txt -w "[%{http_code} %{exitcode}]\n" https://127.0.0.1:P/`

| Mock behaviour | curl 8.24.0 | Port |
|---|---|---|
| DATA first; SETTINGS, GOAWAY, PUSH_PROMISE or MAX_PUSH_ID on a request stream; bad QPACK; truncated frame; second SETTINGS; control stream closed | 56, `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE` | 56, `nghttp3_conn_read_stream returned error: ERR_H3_FRAME_UNEXPECTED` (or `ERR_QPACK_DECOMPRESSION_FAILED`, `ERR_H3_FRAME_ERROR`, `ERR_H3_CLOSED_CRITICAL_STREAM`) |
| FIN with no headers, or after only a 103 | 56, same `ERR_CALLBACK_FAILURE` text | **95**, `HTTP/3 stream 0 was closed cleanly, but before getting all response header fields, treated as error` |
| 60 KB header field | `[200 56]`, status and earlier headers in `head.txt` | `[000 56]`, empty `head.txt` |

- **Connect texts, same exit code:**
  - `--tls-max 1.2`: curl ends `SSL connect error`, port `Could not connect to server`.
  - Untrusted certificate: curl `Failed to connect to H port P after N ms: SSL peer certificate or SSH remote key was not OK`. The port on Linux: `SSL certificate problem: self-signed certificate`.
  - Wrong pin: curl `Failed to connect to ... SSL public key does not match pinned public key`. The port on Linux: `SSL: public key does not match pinned public key`.
  - A route from `--connect-to` or alt-svc: the port omits curl's `via HOST:ALTPORT`.
- **Likely source:** `Http3StreamConnection.cs`; the QUIC dial failure messages.
- **Acceptance check:** each row gives curl's exit code and text.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-566's acceptance check holds on the platforms it names.
- [ ] STD-567's acceptance check holds on the platforms it names.
- [ ] STD-568's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
