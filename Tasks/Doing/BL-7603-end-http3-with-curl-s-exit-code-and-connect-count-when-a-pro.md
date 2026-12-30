---
id: BL-7603
title: End --http3 with curl's exit code and connect count when a proxy breaks both tunnels
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-2039-a-broken-connect-udp-tunnel-ends-as-the-connect-it-is-part-of.md, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Connecting.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.QuicRacing.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3BothTunnelsBroken.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectResult.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ConnectResultFirstAttemptTests.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7603 — End --http3 with curl's exit code and connect count when a proxy breaks both tunnels

## Goal

`--http3` through an HTTP proxy that breaks both the UDP and the TCP tunnel ends with the exit code and `%{num_connects}` that curl 8.24.0 gives.

## Context

Left over from BL-7598, whose Notes hold the measurements. With `--http3` (not `--http3-only`) both programs fail, but Curl reports the TCP attempt's exit code, 35, where curl often gives 56, 55 or 28, and counts 1 connect where curl counts 2.

## Acceptance criteria

- [x] curl 8.24.0 is measured at least 20 times for each way the proxy breaks a tunnel, on Windows and Linux, and Notes say which answers are always the same and which depend on timing.
- [ ] Curl gives curl's exit code and `%{num_connects}` wherever curl always gives the same one.
- [x] Unit tests pin them.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Fixed by session lane 3 on 2026-12-29 in 2e1a86df2d; ADR-2039 is brought up to date. GitHub's whole CI run 52654762217 passed, quality gates included.

- Measured: curl 8.24.0, 20 runs of each of 24 ways to break both tunnels, over HTTP/1.1 and HTTP/2 proxies, on Windows and Linux. Always the same: `%{num_connects}` 2, `%{size_header}` the sum of both replies, the exit code of the QUIC attempt and, as a rule, the message of the TCP attempt. The exit code depends on timing only when the proxy resets at once: Windows 56, in 1 of 20 runs 55, over either proxy; Linux 56, in 3 of 20 runs 55, for a reset with no reply over HTTP/2. Some messages over HTTP/2 vary too.
- Cause: through a proxy Curl gave the TCP attempt's result alone. It now ends with the QUIC attempt's exit code and counts both attempts.
- Criterion 2 is left open for two cases in which curl always gives another code. A tunnel the proxy ends cleanly: curl waits for the time limit (28), Curl ends at once with 56, kept on purpose (`Documentation/Known-Upstream-Curl-Defects.md`). An HTTP/1.1 tunnel the proxy closes on Linux, 1.5 s after opening it or together with a certificate failure on the TCP side: curl writes first (55), Curl reads the end first (56) (ADR-2039).
- Found by the review before the push: with a time limit the first version counted one reply three times over (`%{size_header}` 156, not 104). The engine adds the recorded replies itself when the report has no reply status. Fixed and pinned.
- Other callers. Measured on Windows against curl: `-Z`, two URLs and `-f` give the same; so do proxies that end the two tunnels in different ways, 12 combinations on both platforms. `--ssh-jump` and WireGuard refuse QUIC before opening anything and keep the TCP result (unit test). `--masque` refuses TCP and is unchanged. `Curl.Api` and `Libcurl` use the same handler and were not run separately. `--retry` now sees exit 28 where curl does.
- Left, without a wrong exit code: `--alt-svc`, where TCP starts first, still counts one connection and one reply, and names the CONNECT and not the CONNECT-UDP refusal; a refused CONNECT-UDP followed by a working TCP transfer counts 1 connection where curl counts 2; `%{num_headers}` is 4, curl's 2, when both replies came late and a time limit ended the transfer.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 36210775 6fa3df15 8970c151 c271975f efc6e1b7.
