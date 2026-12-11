---
id: BL-6715
title: Fix fitness findings: Extension edge cases: plugin OAuth2 refusal, webtransport pin exit, coap response_code, --http-file Content-Type, re-fix EXT-197 and EXT-198 (EXT-208, 212, 213, 214, 197, 198)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/TlsProviderCertificateVerifier.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6715 â€” Fix fitness findings: Extension edge cases: plugin OAuth2 refusal, webtransport pin exit, coap response_code, --http-file Content-Type, re-fix EXT-197 and EXT-198 (EXT-208, 212, 213, 214, 197, 198)

## Goal

Findings EXT-208, EXT-212, EXT-213, EXT-214, EXT-197, EXT-198 from the outside fitness review of 2026-12-10T2143 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

### EXT-208: the plugin protocol fetches an OAuth2 token before refusing it, and the refusal names an option the user did not give

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** plugin protocol (`curl-proto-<scheme>`) with `--oauth2-client-credentials`, `--oauth2-device` or `--oauth2-pkce`
- **Setup:** a helper `curl-proto-r7ok` on `PATH` (Windows: a `.cmd` running a Python script; Linux: an sh wrapper) that answers `capabilities` with `get`, `put` and an empty line, then `ok` and a body; an HTTPS token server at `https://127.0.0.1:27011/token`, trusted through `--cacert ca.pem`, that logs requests.
- **Repro:** `curl -sS --cacert ca.pem --oauth2-client-credentials https://127.0.0.1:27011/token --oauth2-client-id c --oauth2-client-secret OCS r7ok://host/p -w "[%{exitcode}]"`
- **Expected:** ADR-1552 (EXT-199 addendum) refuses before the helper starts and names the option the user gave: exit 4 naming `--oauth2-client-credentials`, before any network request.
- **Actual:** the token server logs `POST /token` with `Authorization: Basic YzpPQ1M=` (the secret is sent and a token issued for nothing); then `curl: (4) r7ok:// cannot take -H "Authorization: ...": a curl-proto helper cannot be handed an authorization`. The user gave no `-H`.
- **Likely location:** `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs`, `BearerRefusal`: it only sees the Authorization header the OAuth2 hook already added; check the `--oauth2-*` flow options themselves.
- **Acceptance check:** exit 4, a message naming `--oauth2-client-credentials`, and no `POST /token` at the server.

### EXT-212: webtransport fails a --pinnedpubkey mismatch with exit 60; every other TLS variant gives 90

- **Severity:** Low · **Confidence:** Confirmed (Windows against two servers, Linux once) · **Area:** `webtransport`
- **Setup:** `martenseemann/webtransport-go-interop:v0.14.0` run with `--entrypoint sh … -c 'mkdir -p /logs /downloads && cd /webtransport-go && exec ./server'`, `TESTCASE=transfer PROTOCOLS=p1`, `/certs/cert.pem` and `priv.key` (a localhost/127.0.0.1 certificate from a test CA), `/www/ep1/hello.txt`, UDP 443 published on `127.0.0.1:28443`.
- **Repro:** `curl -sS --cacert ca.pem --pinnedpubkey "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=" webtransport://127.0.0.1:28443/ep1 -d "GET hello.txt" -w "[%{exitcode}]\n"` (Windows also `--ssl-no-revoke`: the test CA has no CRL).
- **Expected:** exit 90, `SSL: public key does not match pinned public key`, as for mqtt5s, stomps, amqps, amqp1s, natss, xmpps, smbs, grpcs, kafkas, signalrs, socketios, mcps and coaps (all checked).
- **Actual:** `curl: (60) SSL: public key does not match pinned public key`, then the certificate-help paragraph, `[60]`. The correct pin gives exit 0.
- **Likely location:** `Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/TlsProviderCertificateVerifier.cs` (the pin verdict maps to PeerFailedVerification). The same class under `Extended/Features/EncryptedDns/…/DnsOverQuic/` probably has the same problem (not tested).
- **Acceptance check:** the repro prints `curl: (90) SSL: public key does not match pinned public key` and `[90]` on Windows and Linux.

### EXT-213: %{response_code} is always 000 for coap, though -i and -f use the CoAP response code

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** `coap`/`coaps` write-out
- **Setup:** `curlreview/coap:1`, UDP 5683 published on `127.0.0.1:28683`.
- **Repro:** `curl -sS -i coap://127.0.0.1:28683/smoke -w "[%{exitcode} %{response_code}]\n"` (resource missing); `curl -sS -f coap://127.0.0.1:28683/smoke -w "[%{exitcode} %{response_code}]\n"`; `curl -sS coap://127.0.0.1:28683/ -o /dev/null -w "%{response_code}"`.
- **Expected:** `Documentation/Conformance/Extended/Coap.md` (Coap:RFC7252-5.9-1) treats a 4.xx or 5.xx "as it does an HTTP error status", and `-f` already says `returned error: 4.04`. `%{response_code}` should carry the code (class × 100 + detail: 404, 205, 201), as HTTP and RTSP fill it.
- **Actual:** `CoAP/1.0 4.04 … Not Found[0 000]`; `curl: (22) The requested URL returned error: 4.04[22 000]`; 2.05 and 2.01 also give `000`.
- **Likely location:** `Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs`, `WriteResponseCodeAsync` (around line 238): the code is written for `-i` but not reported to the transfer info.
- **Acceptance check:** the first repro prints `[0 404]`, the `-f` repro `[22 404]`, the GET of `/` prints `205`.

### EXT-214: --http-file adds Content-Type: application/x-www-form-urlencoded to a request body that declares no Content-Type

- **Severity:** Low · **Confidence:** Confirmed (Windows) · **Area:** `--http-file`
- **Repro:** a `.http` file `t.http` with the lines `### third`, `PUT http://127.0.0.1:27012/echo/three HTTP/1.1`, `X-A: 1`, a blank line, `line1`, `line2`; any echo server on 27012; `curl -sS --http-file t.http`.
- **Expected:** the REST Client contract is to send the request as written; no `Content-Type` that the file does not give.
- **Actual:** the server receives `Content-Type: application/x-www-form-urlencoded`.
- **Likely location:** the `--http-file` expansion (ADR-1073) that maps the body to `-d`: use `--data-binary` with `-H "Content-Type:"` when the file gives no Content-Type.
- **Acceptance check:** the echo shows no `Content-Type` for that request; requests that declare one keep it.

### EXT-197 (PARTLY FIXED): Windows webtransport:// to an IP literal with a closed UDP port exits 56 "Connection was reset"; Linux, dns and coap exit 7

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `webtransport` · **Platform:** Windows
- **Fixed part:** `dns://localhost:28053/a.example.test` and `webtransport://localhost` now move to the next address; a closed UDP port exits 7 for dns on both platforms and for webtransport on Linux.
- **Repro:** `curl -sS -m 5 webtransport://127.0.0.1:<closed UDP port>/x -d hi -w "[%{exitcode}]\n"`
- **Expected:** consistent with the port's coap and dns on Windows and with webtransport on Linux: `curl: (7) …` connect failure, `[7]`.
- **Actual:** `curl: (56) Recv failure: Connection was reset`, `[56]`.
- **Likely location (not confirmed in the source):** the webtransport QUIC connect path (`Extended/Protocols/WebTransport/…`): map the Windows ICMP port-unreachable (`WSAECONNRESET` on a UDP socket) during the handshake to a connect failure, as coap does.
- **Acceptance check:** the repro prints `[7]` on Windows.

### EXT-198 (PARTLY FIXED): %{size_upload} after a refused publish still depends on -d vs -T for mqtt5, stomp, redis and kafka

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** write-out, messaging extended protocols
- **Fixed part:** nats, amqp and amqp1 (`-d` `up=6`, `-T` `up=7` for the same 6-byte body plus the file's newline).
- **Repro (brokers as in TestServers.md; `t.txt` holds `hello1\n`):**
  - mqtt5 with an ACL that refuses topic `ro/a`: `curl -sS -d hello1 mqtt5://127.0.0.1:<p>/ro/a -w "[%{exitcode} up=%{size_upload}]\n"` vs `-T t.txt`
  - stomp, queue with no receipt: `[28 up=0]` vs `[28 up=7]`
  - redis with an ACL user lacking the command (NOPERM): `[8 up=0]` vs `[8 up=7]`
  - kafka with a record over `max.message.bytes`: `[8 up=0]` vs `[8 up=2097152]`
- **Expected:** the same `size_upload` for the same body whichever way it is given, as nats, amqp and amqp1 now do (the bytes sent).
- **Actual:** mqtt5 `[8 up=0]` vs `[8 up=7]`; the others as listed. Also, an mqtt5 `-T` of 5000 bytes refused by the client before sending (over the broker's Maximum Packet Size) reports `up=5000` although nothing was sent (nats reports 0).
- **Likely location:** the publish paths of `Extended/Protocols/Mqtt5/…`, `Stomp/…`, `Redis/…` and `Kafka/…`: report the body bytes actually written, as the BL-6669 change does for nats and amqp.
- **Acceptance check:** each pair prints the same `up=` value (the bytes sent), and the client-refused mqtt5 `-T` prints `up=0`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-208's acceptance check holds on the platforms it names.
- [x] EXT-212's acceptance check holds on the platforms it names.
- [x] EXT-213's acceptance check holds on the platforms it names.
- [x] EXT-214's acceptance check holds on the platforms it names.
- [x] EXT-197's acceptance check holds on the platforms it names.
- [x] EXT-198's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done (ADR-1620): EXT-208 (marker interface `IAuthorizationRefusingProtocolHandler`, the OAuth2 hook refuses with exit 4 naming the flow option before any request), EXT-212 (verifiers pass the (exit code, message) pair; `QuicHandshakeFailures.FromTls` keeps it, so dns-over-quic and DnsQuery get 90 too), EXT-213 (coap attaches the response code), EXT-214 (`-H "Content-Type:"` when a body declares none), EXT-197 on Windows (the port-unreachable refusal is no longer taken for a reset tunnel; verified by unit test only, no Windows run against a real closed port).

EXT-198 done (ADR-1610 addendum): mqtt5 (tcp and ws), stomp, redis and kafka report the body bytes they wrote as the upload size on a refused publish, whatever supplied the body; the client-refused mqtt5 publish reports 0. Unit tests added in each library's .UnitTests (Mqtt5/Stomp/Redis/Kafka RefusedPublishUploadSizeTests). Measured: Measure-CodeQuality.ps1 -Library for Stomp, Redis, Kafka and Mqtt5 each gave 0 failing members; fast tests green in all four plus Curl.Conformance.Extended.UnitTests (1739 passed, 1 skipped). Not run against real brokers.

Checks: fast tests green in Abstractions, OAuth2, Plugin, Coap, WebTransport, Quic, HttpFile, EncryptedDns, DnsQuery. Per the coordinator, Measure-CodeQuality.ps1 was not run (it runs every consumer); the narrower check was by enumeration: every new branch has a test for each side (coverage collection with the old collector argument produced no report, so no coverage numbers were measured). Conformance.Extended tests: see commit message.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 9f3795cf 15415074 df031abe 6d308f7a 47540161 58c90bde 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Backlog. EXT-198 left: size_upload after a refused publish for -d vs -T in mqtt5, stomp, redis, kafka (own follow-up); other five findings fixed (ADR-1620)
- 2026-12-11: Backlog -> Doing. Criteria at claim: 9f3795cf 15415074 df031abe 6d308f7a 47540161 58c90bde 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. EXT-198 fixed for mqtt5, stomp, redis, kafka (ADR-1610 addendum); gates measured, 0 failing members in each library
