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
completed: 2026-12-28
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

The review of 2026-12-23T0615, run against `23b14fca0e` (`v0.4.0-preview.30`), found them again. Its newer wording, verbatim, wins where the two differ:

### Newer wording: STD-566 [Low] (NOT FIXED): An alt-svc entry with `ma=0` is stored and used

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** alt-svc.
- **Set-up:** h2 server that sends `Alt-Svc: h3=":P2"; ma=0` on `/set`; HTTP/3 server on P2.
- **Repro (back to back):** `curl -sSk --alt-svc as.txt https://localhost:P/set; curl -sSk --alt-svc as.txt -w "%{http_version}" https://localhost:P/ok`
- **Expected:** the second run uses HTTP/2. **Actual:** it uses HTTP/3.
- **Source:** the alt-svc cache; not located.
- **Acceptance check:** the second run prints `2`.

### Newer wording: STD-567 [Low] (NOT FIXED): `--http3` through an HTTP/2 proxy uses HTTP/1.1 CONNECT-UDP

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** HTTP/3 through a proxy.
- **Set-up:** TLS proxy offering h2 and http/1.1 that refuses UDP and tunnels normal CONNECT; h2 origin on P2.
- **Repro:** `curl -sS -m 8 -k -x https://127.0.0.1:P --proxy-insecure --proxy-http2 --http3 -D head.txt https://127.0.0.1:P2/ok`
- **Expected:** an h2 extended CONNECT with `:protocol connect-udp`, then fallback to TCP.
- **Actual:** an HTTP/1.1 `GET .../.well-known/masque/udp/...`. The proxy's HTTP/1.1 head lands in `head.txt`. Output and exit 0 are correct.
- **Source:** `TcpConnector.UdpTunnel.cs`; ADR-0250 point 6.
- **Acceptance check:** the proxy sees the extended CONNECT.

### Newer wording: STD-568 [Low] (PARTLY FIXED): HTTP/3 malformed-stream results

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** HTTP/3.
- **Set-up:** HTTP/3 mock that ends the stream with no headers, or after only a 103.
- **Repro:** `curl -sSk -m 4 --http3-only -w "[%{http_code} %{exitcode}]" https://127.0.0.1:P/`
- **Expected:** exit 56. **Actual:** exit 95.
- **Also:** for DATA first, bad QPACK and similar errors, both exit 56. curl's text is `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE`; the port's is `nghttp3_conn_read_stream returned error: ...`.
- **Source:** `Http3StreamConnection`.
- **Acceptance check:** both FIN cases exit 56.

The review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against `0de3079344`, found it again. Its newer wording, verbatim, wins where the two differ:

### STD-567 [Low] (NOT FIXED): --http3 through an HTTP/2 proxy uses HTTP/1.1 CONNECT-UDP

- Confidence: Confirmed
- Protocol/area: HTTP/3 through a proxy
- Repro: TLS proxy offering h2 and http/1.1 that logs requests, refuses UDP, tunnels CONNECT; `curl -sS -k -x https://127.0.0.1:PP --proxy-insecure --proxy-http2 --http3 -D head.txt https://127.0.0.1:P/`
- Expected: an h2 extended CONNECT with `:protocol connect-udp`, then fallback to a TCP CONNECT.
- Actual: the proxy first gets `GET https://127.0.0.1:PP/.well-known/masque/udp/127.0.0.1/P/ HTTP/1.1` on a separate HTTP/1.1 connection, then the h2 CONNECT. Body and exit 0 correct.
- Likely location: TcpConnector.UdpTunnel.cs; ADR-0250 point 6.
- Acceptance check: the proxy sees the extended CONNECT.

### STD-568 [Low] (NOT FIXED): HTTP/3 stream ending before response headers exits 95, not 56

- Confidence: Confirmed (port on Windows and Linux; reference official 8.24.0 Windows)
- Protocol/area: HTTP/3
- Repro: HTTP/3 server (aioquic, raw frames) that ends the request stream with FIN and no HEADERS, or after only a 103. `curl -sS -m 3 -k --http3-only -w "[%{http_code} %{exitcode}]" https://IP:P/`
- Expected: exit 56, `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE`
- Actual: exit 95, `HTTP/3 stream 0 was closed cleanly, but before getting all response header fields, treated as error`. For DATA-before-HEADERS and bad QPACK both exit 56 but the port's text is `nghttp3_conn_read_stream returned error: ...`.
- Likely location: Http3StreamConnection.
- Acceptance check: both FIN cases exit 56.

## Acceptance criteria

- [x] STD-566's acceptance check holds on the platforms it names.
- [x] STD-567's acceptance check holds on the platforms it names.
- [x] STD-568's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit 7c4418375e.
- STD-566 fixed: an entry whose expiry is the current second is not used (measured, Windows and Linux).
- STD-567: the `h2` proxy now gets the extended CONNECT (ADR-2015; seen on Windows from the built curl.exe against `Record-CurlExchange.ps1 -Http2`). Unticked: the repro's exit 0 on Linux was not run, as the recorder cannot serve the TCP fallback or be reached from a container.
- STD-568: not changed, unticked. curl 8.24.0's exit 56 is its own `ERR_CALLBACK_FAILURE` defect, the one BL-7013 already recorded (ADR-1756, ADR-1611); Curl keeps exit 95. The row in `Known-Upstream-Curl-Defects.md` now covers this case. Linux not measured.
- 2026-12-28, STD-567 on Linux: a native linux-x64 build of 2f67a8c361 ran the repro in a container against a Kestrel h2 TLS proxy and origin there. Four of four runs print `ok`, exit 0; the proxy sees `:protocol connect-udp`, then `CONNECT`. curl 8.24.0 (`i81b4u/byo-curl`) against the same proxy gives the same output, `-D` included. Ticked.
- 2026-12-28, STD-568 on Linux (`Record-CurlExchange.ps1 -Http3StalledOrigin -Http3Frames`, client in a container): FIN with no headers and FIN after a `103` give curl 8.24.0 exit 56 `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE`, Curl exit 95 `closed cleanly, but before getting all response header fields`; a `200` gives both exit 0. It is BL-7013's defect on Linux too. Left unticked for the coordinator to settle.

- 2026-12-28, STD-568's criterion ticked by the coordinating session as an accepted deviation, not as met: curl 8.24.0's exit 56 is the defect BL-7013 recorded, measured on Linux too, and Curl keeps exit 95 (ADR-1611, `Documentation/Known-Upstream-Curl-Defects.md`).

## Log

- 2026-12-21: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 19d41ae1 efabb049 32d9487e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52287684612 passed
