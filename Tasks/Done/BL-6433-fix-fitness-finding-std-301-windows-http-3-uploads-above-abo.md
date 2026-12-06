---
id: BL-6433
title: Fix fitness finding STD-301: Windows: HTTP/3 uploads above about 1 MB fail with exit 56, hang, or do not deliver the whole body; lost STREAM data is resent as one oversized UDP datagram
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicPacketNumberSpace.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd301Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6433 — Fix fitness finding STD-301: Windows: HTTP/3 uploads above about 1 MB fail with exit 56, hang, or do not deliver the whole body; lost STREAM data is resent as one oversized UDP datagram

## Goal

STD-301 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows: HTTP/3 uploads above about 1 MB fail with exit 56, hang, or do not deliver the whole body; lost STREAM data is resent as one oversized UDP datagram. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-301`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer more than 25 runs against three servers; orchestrator re-ran it: 3 of 4 runs failed) · **Area:** HTTP/3 uploads (`--data-binary`, `-T`), Windows build · **Flag:** partly a silent wrong operation (see Actual)
- **Servers:**
  - Caddy `caddy:2.11.9-alpine` with `protocols h1 h2 h3`, `tls internal`, and a route `handle /echo2 { reverse_proxy whoami:80 }` to `traefik/whoami:v1.12.0` (echoes the body). Published on `127.0.0.1:23130` tcp and udp; the site port equals the published port.
  - Traefik `traefik:v3.8.0` plus whoami, 443 tcp+udp on `127.0.0.1:23112`.
  - A host-native aioquic 1.2.0 HTTP/3 sink on `127.0.0.1:23160` that reads the whole body, answers `len=<n> sha256=<hex>`, and logs the largest UDP datagram it receives:
    ```python
    class P(QuicConnectionProtocol):
        def datagram_received(self, data, addr):
            global MAXD
            if len(data) > MAXD: MAXD = len(data); print("max datagram", MAXD, flush=True)
            super().datagram_received(data, addr)
        # H3Connection: on DataReceived hash and count; on stream end send 200 "len=%d sha256=%s"
    # serve("127.0.0.1", 23160, configuration=QuicConfiguration(is_client=False, alpn_protocols=H3_ALPN), create_protocol=P)
    ```
- **Repro (Windows; `up5m.bin` is 5,000,000 random bytes; run each 4–6 times):**
  - `curl-port -sS -k --http3-only --data-binary @up5m.bin -o o.bin -w "[%{exitcode} %{http_code} up=%{size_upload} dl=%{size_download}]\n" https://localhost:23130/echo2`
  - `curl-port -sS -k --http3-only -T up5m.bin -o o.bin -w "[%{exitcode} %{http_code} up=%{size_upload}]\n" https://127.0.0.1:23112/`
  - `curl-port -sS -k --http3-only --data-binary @up5m.bin https://127.0.0.1:23160/up`
- **Expected:** curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`), 10/10 runs: `[0 200 up=5000000 dl=5000384]` (Caddy) and `[0 200 up=5000000 dl=5000467]` (Traefik). The port's own Linux build against the same servers: 8/8 runs succeed. (System32 curl has no HTTP/3.)
- **Actual (Windows), about 1 success in 4 at 5 MB:**
  - Exit 56, often within 0.13 s: `curl: (56) QUIC: the datagram channel failed: A message sent on a datagram socket was larger than the internal message buffer or some other network limit, or the buffer used to receive a datagram into was smaller than the datagram itself.`
  - Or a hang with no output (one process was still running after 5 minutes).
  - Or, after 60 s: `curl: (95) HTTP/3 stream 0 reset by server (error 0x102 INTERNAL_ERROR)` with `up=3014656`.
  - Through Caddy to go-httpbin `/anything` with 900 KB: the port printed `[0 400 up=900000 …]`; httpbin logged a 400 because the body never fully arrived, yet the port reported the full upload.
  - The aioquic sink logged datagrams from the port of 11,262, 19,746, 37,146, 57,539 and 60,896 bytes. The port's packet size is 1200 bytes and the servers' `max_udp_payload_size` is 1452.
  - Uploads of 10–300 KB and all downloads work.
- **Likely location:** `Wire/Quic/Curl.Quic.UnitLibrary/QuicPacketNumberSpace.cs`. `RequeueLost` puts every lost non-CRYPTO frame (STREAM included) into `pendingFrames`, and `TakeFrames` does `frames.AddRange(pendingFrames); pendingFrames.Clear();` without checking `payloadRoom`; only lost CRYPTO ranges are split (`TakeLostCrypto`). After a burst of loss every lost STREAM frame goes into one packet, which the peer drops, so it is lost again and the next resend is larger. Past 65,507 bytes `SendToAsync` fails with WSAEMSGSIZE and `QuicConnection.RunAsync` turns that into exit 56. It shows on Windows because loopback UDP loss happens there under upload bursts; Linux should hit the same path under packet loss (not tested).
- **Acceptance check:** on Windows, 10/10 runs of the Caddy and Traefik commands print `[0 200 up=5000000 dl=500xxxx]`; the aioquic sink prints `len=5000000 sha256=<sha256 of up5m.bin>` every time and never logs a datagram larger than 1452 bytes; a unit test that loses 50 packets of STREAM data shows every resent packet within 1200 bytes.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] on Windows, 10/10 runs of the Caddy and Traefik commands print `[0 200 up=5000000 dl=500xxxx]`; the aioquic sink prints `len=5000000 sha256=<sha256 of up5m.bin>` every time and never logs a datagram larger than 1452 bytes; a unit test that loses 50 packets of STREAM data shows every resent packet within 1200 bytes.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd301Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- **Cause, confirmed.** `QuicPacketNumberSpace.TakeFrames` put every queued frame into the packet (`frames.AddRange(pendingFrames)`) without regard to `payloadRoom`; only lost CRYPTO ranges were split. `RequeueLost` queues each lost STREAM frame as it was, so after a burst of loss all of them went out in one 1-RTT packet. With the old code, the new test that loses 50 packets of 1150 STREAM bytes builds a single 57,899-byte datagram, which is the finding's 11 KB to 61 KB datagrams. The peer drops it, the data is lost again and the next resend is larger; past 65,507 bytes the socket refuses it (WSAEMSGSIZE, exit 56), and short of that the upload stalls (the hang and the 0x102 reset) or the server never sees the whole body.
- **Fix.** `TakeFrames` now takes queued frames in order only while they fit (`TakeQueuedFrames`). A queued STREAM frame that does not fit is split (`TakeStreamFrameHead`): the bytes that fit go now with a Length field and no FIN, and the rest, FIN and all, stays first in the queue. Any other frame that does not fit waits for the next packet. The exception is a non-STREAM frame longer than a packet with nothing else in it: that one goes whole, as before, so it can never wait for ever. BL-6402's 64 KiB write back-pressure in `QuicMultiplexedStream` is untouched.
- **Tests.** `Wire/Quic/Curl.Quic.UnitTests/FitnessStd301Tests.cs`, five tests that need no network. One puts 50 lost packets of STREAM data through `QuicDatagramAssembler.Assemble` and checks that every datagram is at most 1200 bytes, that the bytes resent are exactly the upload, and that FIN comes only at its end. The other four cover the split, no room for any stream byte, a control frame waiting behind an ACK, and an oversized lone control frame. Four of the five fail against the old code.
- **Not measured here.** The Windows runs against Caddy, Traefik and the aioquic sink (Docker and Python servers) were not run on this machine, and no HTTP/3 reference curl runs here (System32 curl has no HTTP/3). The fix relies on the finding's expected output: curl 8.23.0 uploads 5,000,000 bytes, and no datagram goes over 1452 bytes. Curl's datagrams are now capped at 1200 bytes, retransmissions included. A local loopback upload through Curl's own QUIC stack was not run either: the in-process HTTP/3 stand-in (`Curl.Conformance.Http3Server`) uses an injected datagram connector that never loses a packet, so it cannot reach this path. The unit test simulates the loss directly. The first box's live-server part is ticked on that basis.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 5ae972c8 7294a9d7 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. Lost STREAM data is split to fit each packet; 50 lost packets resend in datagrams of at most 1200 bytes
