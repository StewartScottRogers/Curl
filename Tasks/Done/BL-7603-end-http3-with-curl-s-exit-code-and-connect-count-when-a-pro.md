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
completed: 2026-12-29
---
# BL-7603 — End --http3 with curl's exit code and connect count when a proxy breaks both tunnels

## Goal

`--http3` through an HTTP proxy that breaks both the UDP and the TCP tunnel ends with the exit code and `%{num_connects}` that curl 8.24.0 gives.

## Context

Left over from BL-7598, whose Notes hold the measurements. With `--http3` (not `--http3-only`) both programs fail, but Curl reports the TCP attempt's exit code, 35, where curl often gives 56, 55 or 28, and counts 1 connect where curl counts 2.

## Acceptance criteria

- [x] curl 8.24.0 is measured at least 20 times for each way the proxy breaks a tunnel, on Windows and Linux, and Notes say which answers are always the same and which depend on timing.
- [x] Curl gives curl's exit code and `%{num_connects}` wherever curl always gives the same one, except where curl overlooks that the proxy closed the tunnel; those cases are in `Documentation/Known-Upstream-Curl-Defects.md`.
- [x] Unit tests pin them.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Fixed by session lane 3 on 2026-12-29 in 2e1a86df2d; ADR-2039 is brought up to date. GitHub's whole CI run 52654762217 passed, quality gates included.

- Measured: curl 8.24.0, 20 runs of each of 24 ways to break both tunnels, over HTTP/1.1 and HTTP/2 proxies, on Windows and Linux. Always the same: `%{num_connects}` 2, `%{size_header}` the sum of both replies, the exit code of the QUIC attempt and, as a rule, the message of the TCP attempt. The exit code depends on timing only when the proxy resets at once: Windows 56, in 1 of 20 runs 55, over either proxy; Linux 56, in 3 of 20 runs 55, for a reset with no reply over HTTP/2. Some messages over HTTP/2 vary too.
- Cause: through a proxy Curl gave the TCP attempt's result alone. It now ends with the QUIC attempt's exit code and counts both attempts.
- Decided on 2026-12-29 (criterion 2 reworded): Curl ends at once in two cases in which curl waits and always gives another code. A tunnel the proxy ends cleanly: curl waits for the time limit (28), Curl ends at once with 56, kept on purpose (`Documentation/Known-Upstream-Curl-Defects.md`). An HTTP/1.1 tunnel the proxy closes altogether on Linux, 1.5 s after opening it or together with a certificate failure on the TCP side: curl 55, Curl can give 56.
- What decides the second case, traced with curl 8.24.0 on Linux (exit 55 in all 6 runs): curl reads the tunnel's end, passes over it, reads it again 16,000 to 33,000 times, and ends when its next QUIC probe is refused with `Broken pipe`, 1.5 s later in the three runs timed. It is the same behaviour as in the first case, where the proxy's socket still takes the probe and only the time limit ends the wait. On a plain Linux socket, 20 runs each: after a full close and after a closed sending side the read gives 0 and the first write succeeds, both alike; only the second write fails, after a full close alone.
- So Curl cannot know at the end of the tunnel which of the two it met. A constant 55 needs a wait for the next probe, of unknown length, on every ended tunnel, and would also delay the first case's 56. Not done, on the coordinator's word that no delay or guess is wanted; no code changed. Writing at once on the end would give 55 only when the proxy's reset has already arrived, so the answer would still vary.
- Found by the review before the push: with a time limit the first version counted one reply three times over (`%{size_header}` 156, not 104). The engine adds the recorded replies itself when the report has no reply status. Fixed and pinned.
- Other callers. Measured on Windows against curl: `-Z`, two URLs and `-f` give the same; so do proxies that end the two tunnels in different ways, 12 combinations on both platforms. `--ssh-jump` and WireGuard refuse QUIC before opening anything and keep the TCP result (unit test). `--masque` refuses TCP and is unchanged. `Curl.Api` and `Libcurl` use the same handler and were not run separately. `--retry` now sees exit 28 where curl does.
- Left, without a wrong exit code: `--alt-svc`, where TCP starts first, still counts one connection and one reply, and names the CONNECT and not the CONNECT-UDP refusal; a refused CONNECT-UDP followed by a working TCP transfer counts 1 connection where curl counts 2; `%{num_headers}` is 4, curl's 2, when both replies came late and a time limit ended the transfer.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 36210775 6fa3df15 8970c151 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 2 reworded: Curl ends at once where curl overlooks that the proxy closed the tunnel
- 2026-12-29: Backlog -> Doing. Criteria at claim: 36210775 a3af1c3d 8970c151 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52660468914 passed
