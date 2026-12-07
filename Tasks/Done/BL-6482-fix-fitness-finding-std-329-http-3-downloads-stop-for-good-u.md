---
id: BL-6482
title: Fix fitness finding STD-329: HTTP/3 downloads stop for good under packet loss; without `-m` the transfer never ends (Windows and Linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicPacketNumberSpace.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicStream.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicReceiveCredit.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd329Tests.cs, Wire/Quic/Curl.Quic.UnitTests/QuicPacketNumberSpaceTests.cs, Wire/Quic/Curl.Quic.UnitLibrary/CLAUDE.md]
model: opus
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6482 — Fix fitness finding STD-329: HTTP/3 downloads stop for good under packet loss; without `-m` the transfer never ends (Windows and Linux)

## Goal

STD-329 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/3 downloads stop for good under packet loss; without `-m` the transfer never ends (Windows and Linux). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-329`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer >12 runs, two servers, both builds; orchestrator re-ran it twice on Windows with a lossless control) · **Area:** HTTP/3 / QUIC download · **Flag:** silent wrong operation (hangs; partial data)
- **Setup:**
  - Server: an aioquic 1.9.3 HTTP/3 server whose `/dl?n=N` returns N pattern bytes (`i % 251`), or `caddy:2.11.9-alpine` with `protocols h1 h2 h3`, `tls internal` and `file_server` serving a 20 MB random file `r20m.bin`.
  - Loss proxy: a Python UDP proxy between client and server that drops each datagram with probability p in both directions (no reordering).
- **Repro:**
  - `curl-port -sSk --http3-only -m 60 "https://127.0.0.1:<proxy>/dl?n=20000000" -o out.bin -w "[%{exitcode} dl=%{size_download}]\n"` with p = 0.03.
  - Caddy: `curl-port -sSk --http3-only -m 60 --connect-to localhost:443:127.0.0.1:<proxy> https://localhost/r20m.bin -o out.bin -w "[%{exitcode} dl=%{size_download}]\n"`.
  - Control: the same command straight to the server (no proxy).
- **Expected (curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` through the same 3% proxy, 5 runs against Caddy and aioquic):** `[0 dl=20000000]` in 1.8–2.3 s, sha256 correct.
- **Actual:** Windows, 3% loss: `curl: (28) Operation timed out after 60004 milliseconds with 11497977 out of 20000000 bytes received` (orchestrator runs: 11,497,977 and 11,790,687 bytes; reviewer runs stopped between 11.1 and 12.3 MB). Sampling the output file every 10 s shows progress slowing, then no byte from t=50 s to t=170 s; during the stall the proxy sees no packets in either direction. 0.5% loss: 20.4 MB of 100 MB in 150 s. 10% loss: about 7.3 MB in 45 s. Without `-m`, runs were still going after 300 s. Linux, 3% loss: `(28) … 9516542 out of 20000000`. Control without loss: `[0 dl=20000000]` in 2.7 s.
- **Likely location:** the receive side of `Wire/Quic/Curl.Quic.UnitLibrary`: `QuicPacketNumberSpace.BuildAcknowledgement` and its `received` set (never pruned), `QuicStream.Reassemble` / `DeliverContiguous`, and `QuicReceiveCredit` (MAX_STREAM_DATA / MAX_DATA cadence). Both endpoints fall silent, which points at an ACK or flow-control credit that never reaches the server after losses (for example credit only re-advertised on in-order delivery, or an ACK frame that no longer fits the packet; see STD-301).
- **Acceptance check:** with a 3% loss proxy, 10 of 10 runs on Windows and on Linux print `[0 dl=20000000]` with the correct sha256, each within a few seconds of the reference's time.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] with a 3% loss proxy, 10 of 10 runs on Windows and on Linux print `[0 dl=20000000]` with the correct sha256, each within a few seconds of the reference's time.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd329Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- **Cause.** `QuicPacketNumberSpace` kept every packet number ever received in a `SortedSet`, and `BuildAcknowledgement` walked all of them for every ACK it sent (one per server packet). Each acknowledgement cost more than the last, so the client fell further and further behind the server (its socket buffer overflowed, which is more loss). Every lost packet also added a range the ACK frame carried for ever, unchecked against `payloadRoom`, until the ACK outgrew the datagram and the peer dropped it; with no ACK getting through, the server backs off its probes and both ends go quiet. Credit (`QuicReceiveCredit`) and reassembly (`QuicStream`) were not at fault: lost MAX_DATA and MAX_STREAM_DATA frames are already requeued.
- **Fix.** The received numbers are now at most `MaximumReceivedRanges` (32) runs, largest first, as quic-go keeps; recording a number mostly grows the top run. When a new gap makes one run too many, the lowest run is dropped and everything up to its top counts as a duplicate (RFC 9000 section 13.2.3). The ACK frame always names the largest run and then the newest runs that fit `payloadRoom` (section 13.2.4). `QuicPacketNumberSpaceTests.TakeFrames_GapsInReceivedNumbers_AcknowledgesEveryRange` now passes a room of 100 (it passed 0, which now leaves only the largest range).
- **Measured (Windows 11, Debug `curl.exe` built from this change).** Server: a throwaway Kestrel HTTP/3 server (ASP.NET Core shared framework over Windows msquic), a C# file-based app serving `/dl?n=N` as `i % 251` bytes. Loss proxy: a C# file-based UDP proxy that drops each datagram with probability p both ways (no reordering). Neither is committed.
  - Before the fix, the control run with **no** proxy already stalled: `(28) … 5976439 out of 20000000 bytes` after 60 s. Through a lossless logging proxy the client answered every server packet, but the rate fell from about 2000 to about 600 packets/s over 40 s (5.5 MB).
  - After: control `[0 dl=20000000]` in 9.0 s. **3% loss: 10 of 10 runs `[0 dl=20000000]`, sha256 correct, 3.3-6.0 s**; the proxy's largest client datagram was 1200 bytes (about 7400 of 245000 datagrams dropped each way over the 10 runs). 10% loss: 3 of 3 `[0 dl=20000000]` in 5.9-10.4 s. 100 MB at 3%: `[0 dl=100000000]` in 9 s.
- **Not measured.** Linux: no Linux host here with an HTTP/3 server (WSL has no .NET or msquic, Docker Desktop is not running, and WSL in NAT mode cannot reach a loopback-bound Windows server without a firewall change). The cause and the fix are platform-neutral C#, and CI runs the new unit tests on Linux and macOS, but CI runs no loss proxy, so criterion 1 (which needs Linux too) stays unticked. No reference curl was timed here either (Windows' own curl has no HTTP/3); the finding's reference took 1.8-2.3 s.
- **Measured on Linux (2026-12-07, 13:58-13:59 Arizona), closing the gap above.** Host: WSL 2 Ubuntu (kernel 6.6.87.2, 32 cores), everything inside WSL on loopback, so no Windows firewall or NAT was involved. Curl: a Release (JIT, not AOT) `curl` built in WSL from `d1f4e654ee` (which holds the fix, `56cafe0862`, and `bc1250f0a0`) with the .NET 10.0.404 SDK installed in user space (`~/.dotnet`, run with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` because WSL has no libicu). Server: Caddy 2.11.9 (the finding's second server, its static Linux binary, checksum verified), `protocols h1 h2 h3`, `tls internal`, `file_server` on UDP 8443 serving a 20,000,000-byte random `r20m.bin` (sha256 `7151269067f327e774bedd7eec584e29aa8c5595b53b15038231caddbf5906ff`). The in-repo `Curl.Conformance.Http3Server` was not usable: it is in-memory (no socket) and resends nothing, so it cannot survive a lossy path. Loss proxy: a C# file-based UDP proxy on 9443 that drops each datagram with probability 0.03 both ways, no reordering (rebuilt from the Windows design, not committed). Command: `curl -sSk --http3-only -m 120 --connect-to localhost:8443:127.0.0.1:9443 https://localhost:8443/r20m.bin -o out.bin -w '[%{exitcode} dl=%{size_download}]'`.
  - Control, no proxy: `[0 dl=20000000]` in 3.2 s, sha256 correct.
  - **3% loss: 10 of 10 runs `[0 dl=20000000]`, sha256 correct, 4.1-5.0 s** (4.13, 5.00, 4.95, 4.31, 4.39, 4.34, 4.27, 4.42, 4.40, 4.39 s). Per run the proxy saw about 16,100 client and 15,640 server datagrams and dropped 460-500 client and 422-514 server datagrams; the largest client datagram was 1200 bytes in every run. The finding's reference took 1.8-2.3 s, so each run is within about 3 s of it. WSL's own curl 8.18.0 has no HTTP/3, so no reference was timed here.
- **Fast tests run:** `Curl.Quic.UnitTests` (524, 100% line and branch coverage of `QuicPacketNumberSpace`), `Curl.Conformance.Http3Server.UnitTests`, `Curl.Networking.UnitTests`, `Curl.Extended.Protocol.WebTransport.UnitTests`, `Curl.Extended.Protocol.DnsQuery.UnitTests` and `Curl.Extension.EncryptedDns.UnitTests`: all green. CI runs the rest.
- **BL-6483 (STD-301).** Its ACK-size part has the same cause: the ACK frame is now trimmed to the packet's room, so no client datagram went past 1200 bytes in any run above, 10% loss included. Its 100 MB upload check was not run here.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 2c2ebb51 d051a974 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Blocked. Fix committed and verified on Windows (10 of 10 at 3% loss); the Linux half of criterion 1 needs a Linux host with an HTTP/3 server and loss proxy, which an interactive session with Docker or a Linux machine can run.
- 2026-12-07: Blocked -> Doing. Criteria at claim: 2c2ebb51 d051a974 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Linux half of criterion 1 measured in WSL Ubuntu: 10 of 10 HTTP/3 downloads through a 3% loss proxy to Caddy 2.11.9 print [0 dl=20000000] with the correct sha256 in 4.1-5.0 s
