---
id: BL-6711
title: Fix fitness findings: HTTP/1.1 and proxy -v lines, write-out values and proxy auth on redirects differ from curl (STD-453 to 458)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferException.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadBuilder.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpStatusLine.cs, CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.FirstAuthorization.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthorizationRetry.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6711 â€” Fix fitness findings: HTTP/1.1 and proxy -v lines, write-out values and proxy auth on redirects differ from curl (STD-453 to 458)

## Goal

Findings STD-453, STD-454, STD-455, STD-456, STD-457, STD-458 from the outside fitness review of 2026-12-10T2143 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

### STD-453: -v omits the * <error> line curl writes when it rejects a response head, a chunked trailer or a content encoding

- **Severity:** Low · **Confidence:** Confirmed (Windows; Linux for a, c, j) · **Area:** HTTP/1.1 `-v`
- **Mock:** answers `GET /raw` with these exact bytes, then closes:
  - (a) `HTTP/1.1 200 OK\r\nNoColonHere\r\nContent-Length: 2\r\n\r\nok`
  - (b) `HTTP/1.1 200 OK\r\nContent-Length: 2\r\nContent-Length: 3\r\n\r\nokk` (also `Content-Length: -1`)
  - (c) `HTTP/1.2 200 OK\r\nContent-Length: 2\r\n\r\nok` (also `HTTP/1.1 20 Short`)
  - (d) `HTTP/1.1 099 Low\r\nContent-Length: 2\r\n\r\nok`
  - (e) `HTTP/1.1 200 OK\r\nX: a\x00b\r\nContent-Length: 2\r\n\r\nok`
  - (f) `HTTP/1.1 301 M\r\nLocation: /a\r\nLocation: /b\r\nContent-Length: 0\r\n\r\n`
  - (g) 306 headers of 1000 bytes each
  - (h) a chunked body whose trailer is folded: `…0\r\nT-A: x\r\n y\r\n\r\n`
  - (i) with `--compressed`: `Content-Encoding: xx`
  - (j) with `--compressed`: six stacked `gzip` encodings
- **Repro:** `curl -v -sS [--compressed] http://127.0.0.1:P/raw -o NUL`
- **Expected (System32 curl 8.23.0), the line just before `* closing connection #0`:** (a) `* Header without colon`; (b) `* Invalid Content-Length: value`; (c) `* Unsupported HTTP/1 subversion in response`; (d) `* Unsupported response code in HTTP response`; (e) `* NUL byte in header`; (f) `* Multiple Location headers`; (g) `* Too large response headers: 308159 > 307200`; (h) `* Header without colon` then `* Malformed encoding found in chunked-encoding`; (i) `* Unrecognized content encoding type`; (j) `* Reject response exceeding limit of 5 content encodings`.
- **Actual:** the `*` line is missing; `* closing connection #0`, the final `curl: (N) …` line, exit code, stdout and `-w` match. (`Too many response headers` already prints its line.)
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferException.cs`: `InfoLines` defaults to empty and only the too-many-headers path fills it. Throwers: `HttpResponseHeadReader.cs`, `HttpResponseHeadBuilder.cs`, `HttpStatusLine.cs`, the chunked decoder, the content decoders. Write the failure message as an info line by default, as `failf` does.
- **Acceptance check:** in each case the line just before `* closing connection #0` is the matching curl message above.

### STD-454: -v lacks * HTTP 1.0, assume close after body for an HTTP/2.0 status line on an HTTP/1.x connection

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/1.1 `-v`
- **Mock:** answers `HTTP/2.0 200 OK\r\nContent-Length: 2\r\n\r\nok` and keeps the connection open.
- **Repro:** `curl -v -sS http://127.0.0.1:P/raw http://127.0.0.1:P/echo -o NUL -o NUL -w "[%{http_version} %{num_connects}]\n"`
- **Expected (System32 curl 8.23.0):** `* HTTP 1.0, assume close after body` right after `* Request completely sent off`; `-w` prints `[1 1]` then `[1.1 1]`.
- **Actual:** the line is missing; `-w` is the same and the connection is still closed.
- **Likely location:** `HttpStatusLine.cs` / `HttpConnectionPersistence` (Original/Protocols/Http).
- **Acceptance check:** the repro's `-v` contains that line.

### STD-455: %{http_code} and %{http_connect} are wrong when -L leaves a -p tunnel or the redirect's CONNECT fails

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** write-out, `-p -L`
- **Mock proxy on `127.0.0.1:PX`:** CONNECT `ok.example` → `HTTP/1.1 200 Connection established`, relayed to an HTTP server that answers `/redir?loc=X` with `302`, `Location: X` (keep-alive); CONNECT `ka407.example` → `HTTP/1.1 407 P`, `Proxy-Authenticate: Basic realm="p"`, `Content-Length: 3`, body `abc`; CONNECT `deny.example` → `HTTP/1.1 403 Forbidden`, `Content-Length: 4`; CONNECT `garbage.example` → `garbage line\r\n\r\n`.
- **Repro:** `curl -s -p -L -x http://127.0.0.1:PX --noproxy 127.0.0.1 "http://ok.example/redir?loc=<LOC>" -o NUL -w "[%{http_code} %{http_connect} %{num_connects} %{num_redirects} %{exitcode}]\n"` with `<LOC>` = (a) `http://ka407.example/echo`, (b) `http://deny.example/echo`, (c) `http://garbage.example/`, (d) `http://127.0.0.1:P/echo`.
- **Expected (System32 and byo-curl 8.23.0):** (a) `[000 407 2 1 7]` (b) `[000 403 2 1 7]` (c) `[000 200 2 1 8]` (d) `[200 200 2 1 0]`.
- **Actual:** (a) `[302 407 2 1 7]` (b) `[302 403 2 1 7]` (c) `[302 000 2 1 8]` (d) `[200 000 2 1 0]`. Curl resets the response code to 000 when the redirect's CONNECT fails, and keeps the earlier CONNECT code when the new reply is invalid or the next hop goes direct.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs` (`HttpConnectCode = report.ProxyConnectResponseCode`) and the engine's carry-over of the response code after `ConnectResult.Failed` on a follow hop.
- **Acceptance check:** the four repros print the expected values exactly.

### STD-456: a folded header in a CONNECT reply is written raw by -D and -i, and counted 2 bytes larger in %{size_header}

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** HTTP proxy CONNECT
- **Mock proxy:** answers CONNECT with `HTTP/1.1 200 OK\r\nX: a\r\n b\r\n\r\n`, then relays to an HTTP server.
- **Repro:** `curl -sS -p -x http://127.0.0.1:PX http://hdrfold.example/echo -o NUL -D - -w "[%{size_header}]\n"`
- **Expected (System32 and byo-curl 8.23.0):** `-D` shows `X: a b` on one line, and `[66]`.
- **Actual:** `-D` and `-i` show `X: a` and ` b` on two lines, and `[68]`. (The `-v` line was fixed by STD-394; an origin server's folded header already matches.)
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs`, where the CONNECT header bytes reach header output and `ProxyConnectHeaderBytes`: unfold them as the origin head reader does.
- **Acceptance check:** the repro prints `X: a b` and `[66]`.

### STD-457: a failed CONNECT (non-2xx or invalid reply) leaves %{remote_ip}, %{remote_port}, %{local_ip} and %{local_port} empty

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** write-out with `-p`
- **Proxy:** the mock proxy of STD-455 (407, 403 and `garbage line` replies), or squid `ubuntu/squid:6.6-24.04_edge` with auth required and no `-U`.
- **Repro:** `curl -sS -p -x http://127.0.0.1:PX http://ka407.example/echo -o NUL -w "[%{remote_ip} %{remote_port} %{local_ip} %{http_connect} %{exitcode}]\n"`
- **Expected (System32 and byo-curl 8.23.0):** `[127.0.0.1 PX 127.0.0.1 407 7]` (403: `… 403 7`; garbage: `… 000 8`). (WSL curl 8.18 leaves them empty; this changed after 8.18.)
- **Actual:** `[ -1  407 7]`, and the same for 403, garbage and squid's 407; `%{json}` has `remote_ip ''`, `remote_port -1`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs` (`TunnelFailure`) returns `ConnectResult.Failed(...)` without `.WithEndPointsBeforeFailure(dialed.LocalEndPoint, dialed.RemoteEndPoint)`, which `TcpConnector.HttpProxyTunnel.cs:273` and `TcpConnector.TlsHandshake.cs` already add.
- **Acceptance check:** the repro prints `[127.0.0.1 PX 127.0.0.1 407 7]`, and likewise for 403 and the garbage reply.

### STD-458: with --proxy-digest or --proxy-anyauth and no tunnel, -L gets a fresh 407 on every redirect hop; curl authenticates each hop at once

- **Severity:** Low · **Confidence:** Confirmed (Windows; Linux for the squid `--proxy-digest` case) · **Area:** proxy auth with redirects
- **Servers:** squid `ubuntu/squid:6.6-24.04_edge` with the review workspace's `docker/squid/squid.conf` (Basic and Digest, `proxyuser:proxypass`) on `127.0.0.1:PS`; `mccutchen/go-httpbin:2.26.0` on `HB`; gost `gogost/gost:3.3.3 -L "http://pu:pp@:8080"` on `PG`.
- **Repro:** `curl -sS -x http://127.0.0.1:PS -L -U proxyuser:proxypass --proxy-digest http://HB/redirect/2 -o NUL -w "[%{http_code} %{num_redirects} %{size_header}]\n"`; the same with `--proxy-anyauth`; `curl -sS -x http://127.0.0.1:PG -U pu:pp --proxy-anyauth -L http://HB/redirect/2 -o NUL -w "[%{http_code} %{num_redirects} %{num_connects}]\n"`.
- **Expected (System32 8.23.0, byo-curl 8.23.0, WSL 8.18):** squid `[200 3 1386]`; gost `[200 3 4]`; in `-v` only the first request gets a 407 and every later hop carries `Proxy-Authorization: Digest … nonce=<same nonce>`.
- **Actual:** squid `[200 5 2446]` (Windows and Linux); gost on Windows 6 connections and 5 redirects; in `-v` every hop is sent first without `Proxy-Authorization`, gets a 407, and is resent with a new nonce (so the proxy also sees every URL twice). The tunnel form (`-p -L`) and origin `--digest -L` / `--anyauth -L` match.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.FirstAuthorization.cs` / `HttpProtocolHandler.AuthorizationRetry.cs`: the chosen proxy scheme and its Digest state are not carried to the next request of a `-L` chain.
- **Acceptance check:** the squid repro prints `[200 3 1386]`, gost prints `[200 3 4]`, and `-v` shows one 407 only.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-453's acceptance check holds on the platforms it names.
- [ ] STD-454's acceptance check holds on the platforms it names.
- [ ] STD-455's acceptance check holds on the platforms it names.
- [ ] STD-456's acceptance check holds on the platforms it names.
- [ ] STD-457's acceptance check holds on the platforms it names.
- [ ] STD-458's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.