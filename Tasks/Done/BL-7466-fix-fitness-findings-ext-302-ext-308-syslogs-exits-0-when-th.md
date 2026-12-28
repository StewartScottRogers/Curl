---
id: BL-7466
title: Fix fitness findings EXT-302, EXT-308: syslogs exits 0 when the collector refused the TLS connection
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Syslog, Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Transfer/Networking/Curl.Networking.IntegrationTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Hosts/Curl/Curl.Console.UnitTests, Documentation/Protocols.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7466 — Fix fitness findings EXT-302, EXT-308: syslogs exits 0 when the collector refused the TLS connection

## Goal

EXT-302, EXT-308 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-302 [High] (new): syslogs exits 0 although the collector rejected the TLS connection and discarded every message

- Confidence: Confirmed (real syslog-ng 4 with mutual TLS, OpenSSL s_server, Python mock; Windows and Linux)
- Protocol/area: syslogs
- Repro: collector that requires a client certificate, e.g. syslog-ng `source s { syslog(transport("tls") port(6514) tls(key-file("srv.key") cert-file("srv.pem") ca-file("ca.pem") peer-verify(required-trusted))); };` (image balabit/syslog-ng), or `openssl s_server -accept 6514 -cert srv.pem -key srv.key -CAfile ca.pem -Verify 1 -verify_return_error -quiet`. Then, with no --cert: `curl -sS -k -d hi "syslogs://127.0.0.1:6514/"; echo $?`
- Expected: a non-zero exit (curl reports the TLS alert, as it does for https to the same server: 35/56). Nothing was accepted, so "sent" is false.
- Actual: exit 0, no stderr, the collector logs nothing / "peer did not return a certificate". syslog-ng direct on localhost: 8 of 8 runs exit 0. s_server, Linux: 6 of 6 exit 0. Against a Python mock on bare localhost it sometimes gives 55, but with 50 ms added latency 10 of 10 exit 0. TLS 1.3 only (with --tls-max 1.2 the same case exits 35), and TLS 1.3 is what is negotiated by default.
- Likely location: Curl.Extended.Protocol.Syslog SyslogOctetCountingChannel.CompleteAsync / SyslogTlsTransport: sends close_notify and closes without ever reading, so the server's alert is never seen. Read (bounded wait) until the peer's close or alert after shutting down sending.
- Acceptance check: the repro exits non-zero and names the alert on Windows and Linux, over a link with latency; with a valid --cert it still exits 0.

### EXT-308 [Medium] (new): syslogs ignores --connect-timeout during the TLS handshake

- Confidence: Confirmed
- Protocol/area: syslogs
- Repro: a listener that accepts and never answers (python: s=socket.socket(); s.bind(('127.0.0.1',P)); s.listen(); hold accepted sockets). `curl -sS -k -m 8 --connect-timeout 2 -d x syslogs://127.0.0.1:P/`
- Expected: exit 28 after about 2 s (`Connection timed out after 2000 milliseconds`), as https, ftps, rediss, stomps, kafkas, mqtt5s, xmpps and amqp1s do against the same listener.
- Actual: waits the full -m: `curl: (28) Operation timed out after 8006 milliseconds with 0 bytes received`. Without -m it hangs.
- Likely location: SyslogTlsTransport.OpenAsync calls ITlsProvider.AuthenticateAsClientAsync with only context.CancellationToken, outside the connector's connect-timeout.
- Acceptance check: the repro ends in about 2 s with exit 28.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-302's acceptance check holds on the platforms it names.
- [x] EXT-308's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- 2026-12-27, session lane 7, commit "fix(syslog): BL-7466", ADR-2006. Causes: (1) `syslogs://` sent and closed without reading, so a TLS 1.3 refusal was never seen; it now waits 1 s (half of `-m` if smaller) for the collector's alert or close. Silence or a plain close is exit 0, an alert or reset exit 56. (2) The handshake ran outside the connector, so `--connect-timeout` did not apply. (3) Found on Linux: `ShutDownSendingAsync` discarded received bytes under TLS (false `bad record mac`, or a lost alert); the discard is now at dispose, at most 64 KiB.
- Measured with 50 ms delay, syslog-ng and rsyslog, ports with required and optional client certificate, with and without `--cert`: Windows native 24/24 and Linux 72/72 correct (exit 56 naming the alert only where the certificate was required and missing). Silent listener with `--connect-timeout 2`: exit 28 at 2 s, Windows and Linux. FTPS upload, late close, never close and flooding data connection: exit 0, as curl 8.24.0.
- Memcached TLS login is not affected: every command reads a reply (measured on Linux: exit 56 without `--cert`). No other extended scheme only sends and never reads.
- The in-memory refusing-collector test in Curl.Console is Windows only (on Linux that server refused without an alert, CI run 52173851811); `SyslogTlsTransportTests` pins the alert path everywhere.
- Full CI on GitHub for 66c964d342 (run 52176847799): build and fast tests on Windows and Linux and all four quality gates passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 08938c6c 4046d3a5 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52186258836 passed
