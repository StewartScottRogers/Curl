---
id: BL-6233
title: Fix fitness finding STD-273: HTTP/3 downloads fail with exit 56 after about 100-137 KB per connection
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Quic.UnitLibrary/QuicTransportParameters.cs, Curl.Quic.UnitLibrary/QuicReceiveCredit.cs, Curl.Quic.UnitLibrary/QuicStreamSet.cs, Curl.Quic.UnitTests/QuicReceiveFlowControlLargeDownloadTests.cs, Curl.Quic.UnitLibrary/QuicClientConnectionState.cs, Curl.Quic.UnitLibrary/CLAUDE.md, Curl.Quic.UnitTests/QuicTestServer.cs]
model: opus
model: opus
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6233 — Fix fitness finding STD-273: HTTP/3 downloads fail with exit 56 after about 100-137 KB per connection

## Goal

STD-273 from the outside fitness review of 2026-12-02T1448 no longer reproduces: HTTP/3 downloads fail with exit 56 after about 100-137 KB per connection. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High (every HTTP/3 download larger than about 128 KB fails, on both platforms, with two server implementations) · **Confidence:** Confirmed (more than 15 runs; re-verified by the orchestrator) · **Area:** HTTP/3 (`--http3`, `--http3-only`), Windows and Linux.
- **Servers:**
  - Caddy: `docker run -d --name caddy -p 127.0.0.1:44130:44130 -p 127.0.0.1:44130:44130/udp -v <dir>/Caddyfile:/etc/caddy/Caddyfile:ro -v <dir>/www:/srv:ro caddy:2.11.9-alpine`, with the Caddyfile `{ local_certs skip_install_trust servers { protocols h1 h2 h3 } }` followed by `https://localhost:44130 { tls internal root * /srv file_server }`; `www/big.bin` is 1,000,000 random bytes.
  - Traefik: `traefik:v3.8.0` in front of `traefik/whoami:v1.12.0` as in the review workspace's `docker/traefik/README.md`, HTTPS and HTTP/3 on `127.0.0.1:44112` (443/tcp and 443/udp).
- **Repro:**
  - `curl -sS -k --http3-only -o p.bin -w "[%{exitcode} %{size_download} %{http_version}]\n" https://localhost:44130/big.bin` (the same with `--http3`)
  - `curl -sS -k --http3-only -o p.bin -w "[%{exitcode} %{size_download}]\n" "https://127.0.0.1:44112/data?size=200000"`
  - two 100 KB downloads on one connection: `curl -sS -k --http3-only -o a.bin -o b.bin -w "[%{exitcode} %{size_download}]" "https://127.0.0.1:44112/data?size=100000" "https://127.0.0.1:44112/data?size=100000"`
- **Expected (curl 8.23 `i81b4u/byo-curl:8.23.0-2026120101` and Fedora curl 8.21 `curlreview/curl-fedora:1`, the HTTP/3-capable references):** `docker run --rm i81b4u/byo-curl:8.23.0-2026120101 -sS -k --http3-only -o /dev/null -w "[%{exitcode} %{size_download} %{http_version}]" --connect-to ::host.docker.internal:44130 https://localhost:44130/big.bin` prints `[0 1000000 3]`; Traefik `size=200000` prints `[0 200000 …]`; a 300 KB `--data-binary` POST to Traefik's echo prints `[0 200 up=300000 dl=300466]`.
- **Actual (.NET):** `curl: (56) Failure when receiving data from the peer`, exit 56. Caddy: `[56 118400 3]`, `[56 120505 3]` (orchestrator: `[56 114683 3]`, `[56 104079 3]`, `[56 121866 3]`). Traefik 200000: `[56 131579]`; 1000000: `[56 136680]`; 120000 succeeds in 1 of 3 runs. Two 100 KB downloads: the first succeeds, the second fails `[56 32710]`. POST echo: `[56 200 up=300000 dl=65523]`. Linux build: `[56 136498]`. Downloads up to 100 KB, and HTTP/2 to the same server (`[0 1000000 2]`), work. Traefik's access log shows the response cut short (`200 128628`).
- **Likely location:** QUIC receive flow control in `Curl.Quic.UnitLibrary`: `QuicTransportParameters.cs` advertises `InitialMaxStreamDataBidiLocal = 32768`; `QuicReceiveCredit.cs` (`TakeRaise`) and `QuicStreamSet.cs` raise the limits and send MAX_STREAM_DATA / MAX_DATA. The connection fails after about four windows and the failure carries over to the next request on the same connection, so check the raise-and-send path and the connection-level (MAX_DATA) accounting.
- **Acceptance check:** the Caddy command prints `[0 1000000 3]` and `cmp p.bin www/big.bin` succeeds; the two-download Traefik command prints `[0 100000][0 100000]`; the same on the Linux build.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the Caddy command prints `[0 1000000 3]` and `cmp p.bin www/big.bin` succeeds; the two-download Traefik command prints `[0 100000][0 100000]`; the same on the Linux build.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Quic.UnitTests/QuicReceiveFlowControlLargeDownloadTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause was not flow control but a key update. Reproduced on the branch against Caddy
  `caddy:2.11.9-alpine` (`[56 132411 3]`, `[56 133817 3]`); a temporary trace showed the
  server's CONNECTION_CLOSE: error 0x0e KEY_UPDATE_ERROR, "received ACK for key phase 1, but
  peer didn't update keys". quic-go (Caddy, Traefik) starts its first key update after 100
  packets (about 130 KB). `QuicPacketProtection.Unprotect` already moved the receiving keys to
  the next phase and reported `KeyPhaseChanged`, but `QuicClientConnectionState` never acted on
  it, so the client kept sending (and acknowledging) under the old keys. Fix:
  `QuicClientConnectionState.FollowPeerKeyUpdate` updates the 1-RTT sending keys when a
  received packet changes the key phase (RFC 9001 section 6.2). `touches` widened to
  `QuicClientConnectionState.cs`, the library's `CLAUDE.md` and the test server
  `Curl.Quic.UnitTests/QuicTestServer.cs` (new `UpdateKeys`, `KeyPhase`, `ClientKeyPhases`).
  The flow-control files the finding named needed no change.
- Measured after the fix (Debug build, Windows): Caddy `--http3-only` big.bin `[0 1000000 3]`
  five runs, `--http3` once, `cmp` identical each time; Traefik `traefik:v3.8.0` +
  `traefik/whoami:v1.12.0` two 100 KB downloads `[0 100000][0 100000]` three runs,
  `size=1000000` `[0 1000000 3]`, 300 KB POST `[0 200 up=300000 dl=300437]`. Reference curl
  8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`) on Traefik `size=1000000`: `[0 1000000 3]`.
- Linux build: self-contained linux-x64 publish (non-AOT) run in `mcr.microsoft.com/dotnet/sdk:11.0`
  with `--connect-to` to the host: Caddy `[0 1000000 3]` and `cmp` identical; Traefik two
  downloads `[0 100000][0 100000]`.
- Unit test `QuicReceiveFlowControlLargeDownloadTests` (file name fixed by the criterion; the
  class comment says the cause was the key update): a 1200-byte download over a 100-byte
  window in 24 packets, the in-memory server updating keys every 4; checks every client 1-RTT
  packet after an update carries the server's phase, every byte arrives, and MAX_STREAM_DATA
  rose past the response. Fails without the fix, passes with it.
- `dotnet build Curl.slnx -warnaserror` clean; fast tests green: Quic 512, Http3 362,
  Networking 5179 (33 skipped), Conformance.Http3Server 70, DnsQuery 280 (8 skipped),
  WebTransport 92, EncryptedDns 107, Console 3584 (41 skipped), Engine 3360 (7 skipped),
  Api 1040 (2 skipped), Libcurl 1561 (1 skipped).

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 94d983a2 0b7ce202 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. HTTP/3 downloads past a server key update finish: the client's sending keys follow the server's key phase
