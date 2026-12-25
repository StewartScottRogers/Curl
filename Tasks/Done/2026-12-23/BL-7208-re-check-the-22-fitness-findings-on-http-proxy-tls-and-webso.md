---
id: BL-7208
title: Re-check the 22 fitness findings on HTTP, proxy, TLS and WebSocket fixed since preview.30
priority: Normal
assignee: Claude
pipeline: direct
depends-on: [BL-7044, BL-7048]
touches: [Documentation/Known-Upstream-Curl-Defects.md]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7208 — Re-check the 22 fitness findings on HTTP, proxy, TLS and WebSocket fixed since preview.30

## Goal

The 22 findings below no longer reproduce in a build of the current branch when the reviewer's own steps are run.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). The review tested `v0.4.0-preview.30`. Tasks closed since then, and the ones this task depends on, fix these findings, but only a run of the reviewer's steps shows that nothing in them was missed: some say more than the finding the fix was written from. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

`P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The review's evidence for each:

| ID | Status in preview.30 | Evidence |
| --- | --- | --- |
| STD-475 | NOT FIXED | Endless chunked 407: exit 28 after 5 s; curl exits 7 at once |
| STD-518 | PARTLY FIXED | Linux; Chain sent for PEM, all-in-one PEM, P12, encrypted and DER keys, `--proxy-cert` and STARTTLS. Fails when the issuer is only in the trust store. |
| STD-530 | NOT FIXED | Windows; also Linux without `-v`; `[0]` exit 56, references `12345[5]` exit 56. |
| STD-531 | NOT FIXED | Custom `Host` and its cookie still sent to another port or to https |
| STD-534 | NOT FIXED | Windows exit 67; Linux sends an extra request with an empty Digest user |
| STD-536 | NOT FIXED | GOAWAY with an error code before the response head gives 56; curl exits 0 |
| STD-537 | NOT FIXED | `[101 52]` at once; curl gives `[101 28]` after `-m` |
| STD-538 | NOT FIXED | All three rows unchanged |
| STD-539 | NOT FIXED | 417 returned; curl resends and gets 200 |
| STD-540 | PARTLY FIXED | h2 103 + reset, h3 103 + reset, and HTTP/1.1 103 + close or garbage now match; WebSocket and "103 then hang" do not |
| STD-541 | NOT FIXED | HTTP/3 DATA after trailers accepted with exit 0; curl exits 56 |
| STD-559 | NOT FIXED | Same three `Location` forms; seven others match |
| STD-554 | NOT FIXED | Reconnects, exit 0; curl exits 56 |
| STD-555 | NOT FIXED | Reset still reported as `Proxy CONNECT aborted` |
| STD-558 | NOT FIXED | Windows, Linux; `Connection timeout after N ms` where 8.24.0 says `Proxy CONNECT aborted due to timeout`. |
| STD-562 | NOT FIXED | Address type 9: 97 at once; curl waits, then 28 |
| STD-563 | NOT FIXED | Both parts unchanged |
| STD-565 | NOT FIXED | Exit 92; curl exits 0 |
| STD-569 | PARTLY FIXED | Close after HEADERS with `-I` now matches; other rows remain. "`content-length` in trailers" row WITHDRAWN: curl 8.24.0 also exits 0 |
| STD-570 | PARTLY FIXED | HTTP/2 values with outer spaces now match; the rest differ |
| STD-571 | NOT FIXED | HTTP/2 counters still wrong. HTTP/3 not retested |

The findings, verbatim:

### STD-475 [Medium] (NOT FIXED): A chunked 407 body after rejected proxy credentials is read to the end

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** CONNECT.
- **Set-up:** proxy answers CONNECT with 407, `Proxy-Authenticate: Basic realm="p"`, `Transfer-Encoding: chunked`, then `5\r\nhello\r\n` every 0.3 s forever.
- **Repro:** `curl -sS -p -x http://127.0.0.1:P -U a:b -m 5 -w "[%{http_connect} %{http_code} %{exitcode}]" http://s.example/`
- **Expected:** at once `[407 000 7]`, `CONNECT tunnel failed, response 407`.
- **Actual:** `[407 000 28]` after 5 s. A truncated body gives 56 `Proxy CONNECT aborted`. A bad chunk size gives 56 `chunk hex-length char not a hex digit: 0x7a`.
- **Source:** `TcpConnector.ProxyChallenge.cs`, `GiveUpOnUnanswered407Async`.
- **Acceptance check:** all three bodies give exit 7 at once.

### STD-518 [Medium] (PARTLY FIXED): Issuing intermediate in the trust store is not added to a lone client certificate

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Medium, Confirmed. Client certificates. Linux.**
- **Set-up:** `openssl s_server -Verify 5 -verify_return_error -CAfile root.pem -cert leaf.pem -key leaf.key -www`; `capathint` is a hashed directory holding the intermediate.
- **Repro:** `curl -q -sS --cacert root.pem --capath capathint --cert cli.crt --key cli.key https://localhost:P/`
- **Expected:** 200.
- **Actual:** exit 56, `tlsv1 alert unknown ca`.
- **Source:** the client-chain code changed by BL-6974; filed as BL-7064.
- **Acceptance:** 200.

### STD-530 [Medium] (NOT FIXED): Data received before a fatal TLS alert is dropped

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Medium, Confirmed. TLS receive. Windows, and Linux without `-v`.**
- **Set-up:** TLS server (1.2 or 1.3) that sends an HTTP response header, 5 body bytes `12345`, then a fatal alert.
- **Repro:** `curl -q -sS -k -w '[%{size_download}]' https://localhost:P/`
- **Expected:** `12345[5]`, exit 56.
- **Actual:** `[0]`, exit 56. A 50000-byte body is cut to 32768. On Linux, `--trace-ascii` keeps the data.
- **Source:** the `SslStream` read path in `Transfer/Networking`; BL-7001.
- **Acceptance:** `12345[5]` and `[50000]`.

### STD-531 [Medium] (NOT FIXED): A custom `Host` header and its cookies follow a redirect to another port or scheme

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** redirects, cookies.
- **Set-up:** server on P answers 302 with `Location: http://127.0.0.1:P2/x` and `Set-Cookie: a=b; domain=foo`.
- **Repro:** `curl -sSL -b "" -H "Host: foo" http://127.0.0.1:P/`
- **Expected:** the second request has `Host: 127.0.0.1:P2` and no cookie.
- **Actual:** it has `Host: foo` and `Cookie: a=b`. A redirect to https does the same, also with `--location-trusted`. `Authorization` is dropped correctly.
- **Source:** `RedirectFollower.cs` or the request-head builder; not confirmed.
- **Acceptance check:** the second request shows its own host and no cookie.

### STD-534 [Medium] (NOT FIXED): An empty user with Digest behaves differently

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium on Windows, Low on Linux. **Area:** authentication.
- **Set-up:** server answers 401 with `WWW-Authenticate: Digest realm="r", nonce="n"` and the body `body`.
- **Repro:** `curl -sS --digest -u : http://127.0.0.1:P/`
- **Expected:** one request, body printed, exit 0.
- **Actual, Windows:** no body, `curl: (67) Login denied`.
- **Actual, Linux:** a second request with `Digest username=""`, exit 0.
- **Also:** `--anyauth` does the same. On Windows `--proxy-digest -U :` gives 67; curl gives 0, or 7 with `-p`.
- **Source:** not located.
- **Acceptance check:** one request, body printed, exit 0 on both platforms.

### STD-536 [Medium] (NOT FIXED): An HTTP/2 GOAWAY with an error code loses a complete response

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** HTTP/2.
- **Set-up:** h2c mock that answers the request with GOAWAY (last stream 1, code 11), then HEADERS 200 and DATA `abcdef` with END_STREAM.
- **Repro:** `curl -sS -m 4 --http2-prior-knowledge -w "[%{http_code} %{exitcode}]" http://127.0.0.1:P/`
- **Expected:** `abcdef[200 0]`.
- **Actual:** `[000 56]`, `Recv failure: Connection reset by peer`. Codes 1, 2 and 13 do the same; code 0 works.
- **Related:**
  - Code 11, a partial body, then close: port 56 and no data; curl 18 and 3 bytes.
  - Code 13 with last stream 0, then close: port 92; curl 52.
- **Source:** GOAWAY handling in `Http2Session.cs` or `Http2Connection.cs`; not confirmed.
- **Acceptance check:** codes 1, 2, 11 and 13 all print `abcdef[200 0]`.

### STD-537 [Medium] (NOT FIXED): `-I` on a WebSocket URL exits 52 at once

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** ws, wss.
- **Set-up:** server sends a valid 101, then stays silent with the connection open.
- **Repro:** `curl -sS -m 4 -I -w "[%{http_code} %{exitcode}]" ws://127.0.0.1:P/`
- **Expected:** `[101 28]` after 4 s. **Actual:** `[101 52]` at once.
- **Source:** `WsProtocolHandler.EndWithoutFrames`.
- **Acceptance check:** exit 28 for ws and wss.

### STD-538 [Medium] (NOT FIXED): WebSocket response heads over 100 KB are refused, and curl's 300 KB limit is missing

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** WebSocket.
- **Repro:** `curl -sS -m 4 -w "[%{http_code} %{exitcode}]" ws://127.0.0.1:P/`

| Mock reply | curl | Port |
|---|---|---|
| 101 with four 50 KB headers, frame `x`, close | exit 0 | exit 100 |
| 404 with the same headers | exit 22 | exit 100 |
| Six 60 KB 103 heads, then 101 | exit 56, `Too large response headers: 360136 > 307200` | exit 0 |

- **Source:** `WsUpgradeResponseReader.MaximumHeadLength`.
- **Acceptance check:** all three exit codes match.

### STD-539 [Medium] (NOT FIXED): A 417 to `Expect: 100-continue` over HTTP/2 is not retried

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** HTTP/2 uploads.
- **Set-up:** h2c mock that answers the first request's headers with 417, and the next request with 200 and the received body.
- **Repro:** `curl -sS -m 5 --http2-prior-knowledge -H "Expect: 100-continue" -d abc -w "[%{http_code} %{num_redirects}]" http://127.0.0.1:P/`
- **Expected:** `abc[200 1]`. **Actual:** `no[417 0]`. `-T` and `-F` do the same.
- **Source:** the 417 retry in `HttpProtocolHandler`; not confirmed.
- **Acceptance check:** the repro prints `abc[200 1]`.

### STD-540 [Low] (PARTLY FIXED): A 103 is lost when no final response follows

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** interim responses.
- **Set-up:** server sends `HTTP/1.1 103 Info`, `Link: </a>`, a blank line, then acts as below.
- **Repro:** `curl -sS -m 4 -D head.txt -w "[%{http_code} %{exitcode}]" ws://127.0.0.1:P/` (also `http://`, `--http2-prior-knowledge`, `--http3-only`)

| Case | curl | Port |
|---|---|---|
| ws, then close, reset, garbage or hang | 103 in `head.txt` and `-w` | `000`, empty `head.txt` |
| ws, then garbage / `HTTP/2 200` | exit 8 / exit 22 | exit 1 / exit 1 |
| http, then reset | `[103 56]` | `[000 56]` |
| h2, then close | `[103 16]` | `[000 16]` |
| http, h2 or h3, then hang; h3, then FIN | 103 in `head.txt` | empty `head.txt` |

- **Also:** a ws reply that starts with `HTTP/2 101` gives exit 22 in curl and 1 in the port.
- **Source:** `WsUpgradeResponseReader`, and the 1xx reporting in the HTTP readers.
- **Acceptance check:** every row matches curl.

### STD-541 [Medium] (NOT FIXED): Malformed HTTP/3 responses are accepted

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Medium. **Area:** HTTP/3.
- **Set-up:** HTTP/3 mock sending HEADERS 200, DATA `ok\n`, a trailer block, then DATA `more`.
- **Repro:** `curl -sSk -m 4 --http3-only -w "[%{http_code} %{exitcode}]" https://127.0.0.1:P/`
- **Expected:** exit 56. **Actual:** `ok`, `more[200 0]`.
- **Also exit 0, where curl gives 56:** a second trailer block; a 204 with `content-length: 3` (confirmed on Linux only).
- **Source:** the HTTP/3 stream reader; not located.
- **Acceptance check:** all three exit 56.

### STD-559 [Low] (NOT FIXED): `%{url_effective}` is not normalised after a redirect

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** `-w`. **Set-up:** server answers 302 with the `Location` below.
- **Repro:** `curl -s -L -m 5 -o o -w "%{url_effective}" http://127.0.0.1:P/`

| Location | curl | Port |
|---|---|---|
| `HTTP://127.0.0.1:1/a/../b?x y` | `http://127.0.0.1:1/b?x+y` | `HTTP://127.0.0.1:1/a/../b?x+y` |
| `http://127.0.0.1:01/x` | `http://127.0.0.1:1/x` | `http://127.0.0.1:01/x` |
| `http://127.0.0.1:1/%7ea/./b` | `http://127.0.0.1:1/%7Ea/b` | `http://127.0.0.1:1/%7ea/b` |

- **Source:** `RedirectFollower.cs`. **Acceptance check:** all three match.

### STD-593 [High] (new): TLS 1.2 renegotiation for a client certificate hangs until the timeout

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **High, Confirmed. Client certificates. Linux.** BL-7070 only suspects this; here it is measured.
- **Set-up:** Apache 2.4.71 mod_ssl, `SSLProtocol TLSv1.2`, `<Location /sec> SSLVerifyClient require </Location>`.
- **Repro:** `curl -q -sS -m 8 --cacert root.pem --cert cli.pem --key cli.key https://localhost:P/sec/`
- **Expected:** 200 (`ci`, `byo`).
- **Actual:** `curl: (28) Operation timed out after 8000 ms with 0 bytes received`. The same happens with `-k`, and with `-v` and no certificate. TLS 1.3 post-handshake authentication works.
- **Source:** `Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs`. ADR-0154 item 3 ignores HelloRequest because "curl never renegotiates", which this measurement contradicts.
- **Acceptance:** 200 with and without `-k`; without a certificate, a prompt exit 56.
- **Second check by the orchestrator:** reproduced once on Linux against Apache 2.4.71; curl 8.24.0 gets the page.

### STD-554 [Low] (NOT FIXED): A cut-short 407 body is retried instead of failing

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** CONNECT.
- **Set-up:** proxy answers the first CONNECT with a Digest 407 and `Content-Length: 100`, sends `abc` and closes. It accepts later connections.
- **Repro:** `curl -sS -m 5 -p -x http://127.0.0.1:P --proxy-digest -U u:p http://h.example/`
- **Expected:** exit 56, one connection. **Actual:** reconnects, exit 0.
- **Source:** `TcpConnector.ProxyChallenge.cs`, `DiscardRejectedBodyAsync`.
- **Acceptance check:** exit 56 after one connection.

### STD-555 [Low] (NOT FIXED): A reset on the second CONNECT has the wrong text

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** CONNECT.
- **Set-up:** proxy sends a complete Digest 407, then resets on the second CONNECT.
- **Repro:** `curl -sS -m 5 -p -x http://127.0.0.1:P --proxy-digest -U u:p http://h.example/`
- **Expected:** exit 56, `Recv failure: Connection was reset` (Windows) or `Connection reset by peer` (Linux).
- **Actual:** exit 56, `Proxy CONNECT aborted`. A clean close is reported correctly.
- **Source:** `HttpProxyTunnel.cs`, `ReadReplyAsync`.
- **Acceptance check:** the reset gives the `Recv failure` text.

### STD-558 [Low] (NOT FIXED): Timeout text for silent proxies

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed. Proxy timeouts. Windows, Linux.**
- **Set-up:** TCP listener that accepts and never answers.
- **Repro:** `curl -q -sS --connect-timeout 1 -p -x http://127.0.0.1:P http://x.test/`; also `-x socks5://127.0.0.1:P` and `socks4://`
- **Expected:** `Proxy CONNECT aborted due to timeout`; for SOCKS, `Connection timed out after N milliseconds`.
- **Actual:** `Connection timeout after N ms` for all three.
- **Source:** proxy connect timeout handling; BL-7044.
- **Acceptance:** texts equal.

### STD-562 [Low] (NOT FIXED): SOCKS5 replies with an unknown address type

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** SOCKS5.
- **Set-up:** SOCKS5 server answers the request with bytes `05 00 00 09 01 02` and holds the connection.
- **Repro:** `curl -sS -m 3 --socks5-hostname 127.0.0.1:P http://h.example/`
- **Expected:** exit 28. If the server closes: 97, `Failed to receive SOCKS response, proxy closed connection`.
- **Actual:** at once 97, `SOCKS5 reply has wrong address type.`
- **Also:**
  - `-v` shows an IPv6 target as `::1:81`, not `[::1]:81`.
  - For reply version 4, curl says `SOCKS5 reply has version 4, version should be 5.` The port says `SOCKS5 reply has wrong version, version should be 5.`
- **Source:** not located.
- **Acceptance check:** exit 28 when held open, and the three texts match.

### STD-563 [Low] (NOT FIXED): Digest and Negotiate edge cases

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** proxy authentication.
- **Part 1, Windows:** `curl -v -m 5 --proxy-digest -U "a<0x01>b:p" -p -x http://127.0.0.1:P http://h.example/` against a Digest 407. curl says `Failed sending CONNECT to proxy`; the port says `An authentication function returned an error`.
- **Part 2, both:** `curl -sS -m 8 -p --proxy-anyauth -U a:b -x http://127.0.0.1:P http://h.example/`, where the proxy sends `Proxy-Authenticate: Negotiate`, then accepts. curl resends and exits 0; the port exits 7 after one CONNECT.
- **Source:** `TcpConnector.ProxyChallenge.cs`, `HttpAuthProblemLines.cs`.
- **Acceptance check:** same text in part 1; exit 0 in part 2.

### STD-565 [Low] (NOT FIXED): `--http2 -I` fails when the server sends DATA after the upgrade

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** h2c upgrade.
- **Set-up:** server accepts `Upgrade: h2c` on the HEAD request, then sends HEADERS 200 and DATA `ok\n` with END_STREAM.
- **Repro:** `curl -sS -m 5 --http2 -I -w "[%{http_code} %{exitcode}]" http://127.0.0.1:P/`
- **Expected:** `[200 0]`. **Actual:** exit 92.
- **Source:** `Http2StreamConnection.cs`.
- **Acceptance check:** exit 0.

### STD-569 [Low] (PARTLY FIXED): HTTP/2 validation differs from curl

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** HTTP/2.
- **Repro:** `curl -sS -m 4 --http2-prior-knowledge -D head.txt -w "[%{http_code} %{exitcode}]" http://127.0.0.1:P/`

| Mock behaviour | curl | Port |
|---|---|---|
| `content-length` in a 103 | 92 | 0 |
| 204 with `content-length: 3`, END_STREAM on HEADERS | 92 | 0 |
| Second GOAWAY with a higher ID; extra SETTINGS ACK; `ENABLE_CONNECT_PROTOCOL` = 2 | 16 | 0 |
| PRIORITY depending on itself | 0 | 16 |
| Close after HEADERS 200, no body | 16 | 18 |
| DATA frame cut after 3 bytes | 3 bytes written | nothing written |

- **Source:** `Wire/Http2/Curl.Http2.UnitLibrary`. **Acceptance check:** each row matches.

### STD-570 [Low] (PARTLY FIXED): Header fields curl drops are written out

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** HTTP/2, HTTP/3.
- **Repro:** `curl -sSk -m 4 --http3-only -D head.txt -w "%{size_header}" https://127.0.0.1:P/`, or `--http2-prior-knowledge http://127.0.0.1:P/`
- **Expected:** curl drops these fields. **Actual:** the port writes them:
  - values holding byte 0x01 or 0x7F (h2, h3);
  - values with outer spaces (h3 only);
  - `content-length: 0` on a 204 (h2, h3);
  - `content-length` in a 103 or in trailers (h3).
- **Also:** trailers are missing from `%{size_header}`: curl 33 and port 15 over h2; 21 and 15 over h3.
- **Source:** the shared field-value validation in the h2 and h3 head readers.
- **Acceptance check:** `head.txt` and `%{size_header}` match.

### STD-571 [Low] (NOT FIXED): HTTP/2 transfer counters are wrong at a timeout

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** `-w`.
- **Repro 1:** `curl -sS -m 3 --http2-prior-knowledge --limit-rate 1K -o out -w "%{size_download}" http://127.0.0.1:P/` with a 300,000-byte response. curl's message and counter both say 8192. The port's message says `0 out of 300000`; its counter says 16384.
- **Repro 2:** `curl -sS -m 2 --http2-prior-knowledge --data-binary @up -w "%{size_upload} %{size_request}" http://127.0.0.1:P/` with a 1.2 MB file, to a server that never opens the window. curl: `130920 131072`. Port: `0 152`.
- **Source:** progress reporting in `Http2StreamConnection`.
- **Acceptance check:** message and counter agree, and `%{size_upload}` is not 0.

## Acceptance criteria

- [x] Every finding above was run on each platform it names, and Notes gives its result.
- [x] Every one that still reproduces, wholly or partly, has its own task with what was measured; the others are named as fixed with their task.

## Notes

### Method (session lane 2, 2026-12-23)

Built curl: `Hosts/Curl/Curl.Console` Debug at 46cb3acc6e, run with `dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj -- <args>`. Reference on Windows: curl 8.24.0 from `Get-ReferenceCurl.ps1`. Each command ran against both, one after the other, against a throwaway PowerShell loopback mock written from the finding's set-up (not committed). `P` is the mock's port. `ref = built` means exit code, stdout and stderr were the same (elapsed-time numbers aside).

### Windows results, part 1

- STD-475 PASS. `-sS -p -x http://127.0.0.1:P -U a:b -m 5 -w "[%{http_connect} %{http_code} %{exitcode} %{time_total}]" http://s.example/` with an endless chunked, a truncated and a bad-chunk-size 407 body: built `[407 000 7]` in 0.17 to 0.32 s, `curl: (7) CONNECT tunnel failed, response 407`; ref = built.
- STD-531 PASS. `-sSL -m 5 -b "" -H "Host: foo" http://127.0.0.1:P/`, the same with `-k` to an https target, and with `--location-trusted`: the second request had its own `Host` and no `Cookie`; exit 0.
- STD-534 PASS on Windows. `--digest -u :`, `--anyauth -u :` and `--proxy-digest -U :` (GET through the proxy): one request, `body[0]`. With `-p`: `[7]`, `CONNECT tunnel failed, response 407`. ref = built.
- STD-536 acceptance check PASS; one related row STILL REPRODUCES. h2c GOAWAY (last stream 1) code 1, 2, 11 and 13 then HEADERS 200 and DATA: `abcdef[200 0]`, ref = built. Code 11, partial body, close: both `abc[200 18]`. Code 13 with last stream 0, then close: curl 8.24.0 says "Downgrades to HTTP/1.1", sends `GET / HTTP/1.1` on a new connection and ends with what that gets (52 when closed, `ok[200 0]` when answered); built stops with `curl: (92) HTTP/2 stream 1 reset by curl (error 0xd HTTP_1_1_REQUIRED)` and makes one connection.
- STD-537 PASS. `-sS -m 4 -I -w "[%{http_code} %{exitcode}]" ws://127.0.0.1:P/` (and `-k` wss): `[101 28]` after 4 s, ref = built.
- STD-538 PASS. Four 50 KB headers on a 101: `[101 0]`; on a 404: `[404 22]`; six 60 KB 103 heads: `[103 56]`, `Too large response headers: 360184 > 307200`. ref = built.
- STD-539 PASS. `--http2-prior-knowledge -H "Expect: 100-continue"` with `-d abc` and `-T file`: `abc[200 1]`; with `-F x=abc` the form body and `[200 1]`. ref = built.
- STD-540 ws, http and h2 rows PASS (ws: close 52, reset 56, garbage 8, hang 28, `HTTP/2 200` 22, a reply starting `HTTP/2 101` 8; http: reset 56, hang 28; h2: close 16, hang 28): same `-w` code and `head.txt` as ref. h3 rows are recorded below.
- STD-554 PASS. `[56]` `Proxy CONNECT aborted` after one connection, ref = built.
- STD-555 PASS. `[56]` `Recv failure: Connection was reset`, ref = built.
- STD-558 texts PASS on Windows. `--connect-timeout 1 -p -x http://` silent proxy: `Proxy CONNECT aborted due to timeout`; socks4, socks5, socks4a, socks5h (targets `127.0.0.1` or a name the proxy resolves): `Connection timed out after N milliseconds`. ref = built. Found beside it: `-x socks5://` with the unresolvable `http://x.test/` and a silent proxy: curl 8.24.0 exits 6 at once, built waits for the timeout and exits 28.
- STD-559 PASS. The three `Location` forms give `http://127.0.0.1:1/b?x+y`, `http://127.0.0.1:1/x` and `http://127.0.0.1:1/%7Ea/b`, ref = built.
- STD-562 PASS. Address type 9 held open: 28; closed: 97 `Failed to receive SOCKS response, proxy closed connection`; reply version 4: `SOCKS5 reply has version 4, version should be 5.`; `-v` to `http://[::1]:81/` through `--socks5` and `--socks5-hostname`: the same lines. ref = built.
- STD-563 PASS. Part 1 (`-U` with byte 0x01): both exit 94 `Failed sending CONNECT to proxy`. Part 2 (`--proxy-anyauth` against Negotiate): two CONNECTs, `ok[0]`. ref = built.
- STD-565 PASS. `--http2 -I` with HEADERS and DATA after the upgrade: `[200 0]`, ref = built.
- STD-569 PASS, all rows, ref = built: `content-length` in a 103 (92) and on a 204 (92), second GOAWAY with a higher ID, extra SETTINGS ACK and `ENABLE_CONNECT_PROTOCOL` 2 (16), self-dependent PRIORITY (`abcdef[200 0]`), close after HEADERS (16), cut DATA frame (18, 3 bytes written).
- STD-570 h2 rows PASS: same `head.txt` and `%{size_header}` as ref for 0x01, 0x7F and outer spaces (40), a 204 with `content-length: 0` (24), `content-length` in a 103 (92, 13) and trailers (60). h3 rows are recorded below.
- STD-571 acceptance check PASS, value STILL DIFFERS on download. Upload (`--data-binary` 1.2 MB, window never opened): both `130920 131072`. Download (`--limit-rate 1K`, 300,000 bytes in 16,384-byte DATA frames, `-m 3`): curl 8.24.0 message and `%{size_download}` 8192 with 8192 bytes written; built message and counter 16384 with 4096 bytes written (same twice).

### Linux method

Built curl: `dotnet publish Hosts/Curl/Curl.Console -p:PublishAot=false -o <temp>` (Release), run with `dotnet curl.dll` in a `mcr.microsoft.com/dotnet/sdk:10.0` container that also ran the mocks and `openssl s_server` (OpenSSL 3.0.13). Reference: `curlimages/curl:8.24.0` sharing that container's network. PKI as the findings describe (root, intermediate, `localhost` leaf, client certificate).

### STD-518, STD-530, STD-593

- STD-518 PASS (Linux). `openssl s_server -Verify 5 -verify_return_error -CAfile root.pem -cert leaf.pem -cert_chain int.pem -key leaf.key -www`; `--cacert root.pem --capath capathint --cert cli.crt --key cli.key`, with and without `-v`: `[200 0]`, ref = built.
- STD-530 PASS. TLS 1.2 and 1.3 server that sends a response head, then 5 or 50,000 body bytes, then a fatal `bad record mac` alert (s_server behind a relay that injects a bad record): `-q -sS -k -w "[%{size_download}]"` gives `12345[5]` and `[50000]` (50,000 bytes written), exit 56, on Windows (built, Schannel text) and Linux without `-v` (and with `--trace-ascii`).
- STD-593 acceptance check PASS for the client-certificate rows; a NEW difference beside them. Stand-in: `openssl s_server -www -tls1_2` and `GET /renegcert` / `/reneg` in place of Apache 2.4.71 (not on this computer). With `--cert cli.pem --key cli.key`, with `--cacert` and with `-k`: both `[200 0]`. With `-v` and no certificate: both `[200 0]`. Without `-v` and without `--cert` (the `SslStream` path), with `--cacert` or `-k`: curl 8.24.0 `[200 0]`, built `[000 56]` `OpenSSL SSL_read: ... unexpected record` at once. NOT CHECKED: a server that requires the certificate (Apache's `SSLVerifyClient require`) with none given.

### Linux results, mock findings

Every Windows command above was run again on Linux (same mocks, in the container). Exit code, output and `head.txt` matched curl 8.24.0 for every case except the differences listed below, so: STD-475, 531, 534, 537, 538, 539, 554, 555, 559, 562, 563 (part 2; part 1's text is Windows only, and on Linux both end `[7]` `CONNECT tunnel failed, response 407`), 565, 569 PASS on Linux too; STD-536 codes, STD-540 ws/http/h2 rows, STD-570 h2 rows and STD-571's own check likewise. STD-558 texts PASS on Linux (same `socks5://` + `x.test` difference as Windows).

### HTTP/3 rows (STD-540, 541, 570)

HTTP/3 stand-in: a file-based app over `Curl.Conformance.Http3Server.UnitLibrary` (not committed). `-sS -k -m 4 --http3-only -D head.txt -o body -w "[%{http_code} %{exitcode} %{size_header}]"`. Reference: the Windows curl 8.24.0 (LibreSSL); on Linux `i81b4u/byo-curl:8.24.0-2026121601` (`curlimages/curl:8.24.0` has no HTTP/3). Windows and Linux gave the same results.

- STD-540 h3 PASS. 103 then hang: `[103 28 27]`, 103 in `head.txt`, ref = built. 103 then FIN (at once, and 500 ms later): 103 in `head.txt` both; curl 8.24.0 exits 56 `ERR_CALLBACK_FAILURE`, built 95. That is the recorded curl defect in `Documentation/Known-Upstream-Curl-Defects.md` (BL-7013), so no task.
- STD-541 PASS. DATA after trailers and a second trailer block: `[200 56 23]`; a 204 with `content-length: 3`: `[204 56 13]`. ref = built.
- STD-570 h3 PASS. 0x01, 0x7F and outer spaces dropped (`[200 0 24]`), `content-length: 0` on a 204 (`[204 0 24]`), in a 103 (`[200 0 42]`) and in trailers (`[200 0 41]`): same `head.txt` and `%{size_header}` as ref.

### Summary

- Fixed (passes the finding's own check), with the task that fixed it: STD-475 (BL-6883, BL-7003), 518 (BL-6974), 530 (BL-7001), 531 (BL-7002), 534 (BL-7007), 537 (BL-7010), 538 (BL-7011), 539 (BL-7012), 540 (BL-7013), 541 (BL-7014), 554, 555, 558, 562, 563 (BL-7044), 559 (BL-7046), 565, 569 (BL-7048), 570 (BL-7048, BL-7110).
- Passes its acceptance check, with a difference left that has its own new task: STD-536 (BL-7009; `HTTP_1_1_REQUIRED` GOAWAY, BL-7275), 558 (`socks5://` unresolvable name, BL-7272), 571 (BL-7048; download counter, BL-7273), 593 (no task names it; Linux renegotiation without `-v` or `--cert`, BL-7274).
- Not checked: STD-593 against Apache, and against a server that requires a certificate when none is given; the `curlimages` comparison for HTTP/3 (no HTTP/3 in it); `i81b4u/byo-curl` for the non-HTTP/3 findings (`curlimages/curl:8.24.0` was used). The mocks are this lane's rebuild from each finding's set-up, not the reviewer's own.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cb9eb4b3 70d3b3cb.
- 2026-12-23: Doing -> Done. Re-check finished: all 22 findings pass their acceptance checks; differences beside them are BL-7272 to BL-7275. No code changed, so no CI run is needed.
