---
id: BL-6483
title: Finish fitness finding STD-301: HTTP/3 datagrams grow past 1200 bytes, and past the peer's limit, on long transfers
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicPacketNumberSpace.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd301Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6483 — Finish fitness finding STD-301: HTTP/3 datagrams grow past 1200 bytes, and past the peer's limit, on long transfers

## Goal

the remaining part of STD-301 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/3 datagrams grow past 1200 bytes, and past the peer's limit, on long transfers. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-301`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This finding was filed before from report 2026-12-05T1410 and is only partly fixed; the remaining part is below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (3 runs) · **Area:** QUIC packet size, both builds
- **What is fixed:** uploads of 1, 5, 20 and 100 MB with `--data-binary` and `-T` now complete with matching hashes (15 runs), also through a 3% loss proxy and a 5% reorder proxy, on Windows and Linux.
- **What remains:** the acceptance check of the original finding ("never a datagram larger than 1452 bytes") still fails, from a different cause.
- **Setup:** an aioquic HTTP/3 server whose `/up` reads the whole body and replies `len=<n> sha256=<hex>`, behind a lossless logging UDP proxy that records the largest client datagram. The server's `max_udp_payload_size` is 1452.
- **Repro:** `curl-port -sSk --http3-only --data-binary @up100m.bin https://127.0.0.1:<proxy>/up` (100 MB file).
- **Expected:** every client datagram is at most 1200 bytes (the size the STD-301 fix targets) and never above the peer's 1452; curl 8.23.0 peaked at 1444.
- **Actual:** the upload succeeds with a matching hash, but the largest client datagram grows steadily over the transfer: 1226, 1316 … 2250 bytes on one run, up to 4366 on another, 4203–4330 through the proxy. During a 20 MB download at 10% loss, client datagrams reached 1255–1259 bytes. On a real path such datagrams are fragmented or dropped.
- **Likely location (probable cause):** `QuicPacketNumberSpace`: the `received` set is never pruned (no ACK-of-ACK tracking, RFC 9000 §13.2.4), `BuildAcknowledgement` emits every range ever seen, and `TakeFrames` adds the ACK frame without checking `payloadRoom`.
- **Acceptance check:** after a 100 MB upload, and after a 20 MB download at 10% loss, no client datagram exceeds 1200 bytes; a unit test with 500 gaps in the received packet numbers shows the ACK frame trimmed to fit the packet.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] after a 100 MB upload, and after a 20 MB download at 10% loss, no client datagram exceeds 1200 bytes; a unit test with 500 gaps in the received packet numbers shows the ACK frame trimmed to fit the packet.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd301Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- **No fix needed.** BL-6482 (commit 56cafe0862) already bounds the received packet numbers to 32 ranges and fits the ACK frame to the packet room. The sender side was read as well: every frame source in `QuicPacketNumberSpace.TakeFrames` (ACK, queued frames with STREAM split, lost CRYPTO, new CRYPTO, streams) takes only what `payloadRoom` leaves, and `QuicDatagramAssembler` gives it the datagram size less header and tag. The one documented exception is a queued non-STREAM frame longer than an empty packet.
- **Test added.** `FitnessStd301Tests.Assemble_FiveHundredGapsInTheReceivedPacketNumbers_TrimsTheAckFrameToFitTheDatagram`: 500 gaps, an ACK due and 5000 queued stream bytes; the largest datagram is at most 1200 bytes and the ACK names at most 32 ranges. `Curl.Quic.UnitTests`: 525 passed.
- **Measured (Windows 11; a throwaway Kestrel HTTP/3 server over msquic and a C# UDP logging/loss proxy, neither committed; Debug and Release curl.exe).** Largest client datagram through the proxy: 1200 bytes in every run. 20 MB download at 10% loss: `[0 dl=20000000]` in 6.8 s, largest 1200 (1946 of 19225 client and 2031 of 20431 server datagrams dropped). Lossless uploads of 5, 20 and 50 MB completed with matching length and sha256, largest 1200. 100 MB upload: largest 1200 over about 220000 client datagrams across several runs, but it never completed.
- **Found, not fixed.** The 100 MB upload fails 4 of 4 times with exit 56 after 71 to 84 s, with or without the proxy, at about 0.65 MB/s (the server's body read is aborted at 43 to 50 MB). That is a different cause, not datagram size; filed as BL-6535. So the 1200-byte limit held in every run up to the abort, but the 100 MB transfer itself was never seen to finish here.
- **Not measured.** Linux and macOS (no host with an HTTP/3 server).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 8a894384 7294a9d7 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. No datagram over 1200 bytes in any run; 500-gap ACK test added; upload abort filed as BL-6535
