---
id: BL-6482
title: Fix fitness finding STD-329: HTTP/3 downloads stop for good under packet loss; without `-m` the transfer never ends (Windows and Linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicPacketNumberSpace.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicStream.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicReceiveCredit.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd329Tests.cs]
model: opus
requirement: none
created: 2026-12-07
completed:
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

- [ ] with a 3% loss proxy, 10 of 10 runs on Windows and on Linux print `[0 dl=20000000]` with the correct sha256, each within a few seconds of the reference's time.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd329Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 2c2ebb51 d051a974 06ae493a efc6e1b7.
