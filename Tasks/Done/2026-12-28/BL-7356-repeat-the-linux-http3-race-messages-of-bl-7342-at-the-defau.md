---
id: BL-7356
title: Repeat the Linux --http3 race messages of BL-7342 at the default 200 ms with a native build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-28
---
# BL-7356 — Repeat the Linux --http3 race messages of BL-7342 at the default 200 ms with a native build

## Goal

A native linux-x64 build of Curl prints curl 8.24.0's messages for the four --http3 race commands at the default happy-eyeballs timer of 200 ms.

## Context

BL-7342 matched curl 8.24.0 on Linux only with --happy-eyeballs-timeout-ms 1000, using a linux-x64 build that was JIT-compiled. At 200 ms that build reported the refused TCP connect after about 280 ms, after QUIC had tried both addresses, so it kept TCP's message. JIT start-up is the supposed cause; the build people get is native, so repeat it with one, for example the linux-x64 package of the next preview release.

Set-up: UDP silent (nothing answers, nothing refuses) on 127.0.0.1:PORT and 127.0.0.2:PORT, for example one `nc -u -l -s ADDRESS -p PORT` for each address, nothing on TCP, fresh for each command. curl 8.24.0 was measured 2026-12-24 with the Docker image i81b4u/byo-curl:8.24.0-2026121601, --network none.

The commands, R standing for --resolve two.test:PORT:127.0.0.1,127.0.0.2, and curl 8.24.0's expected last line, N a count of milliseconds:

1. `curl -sS -v -k --http3 -m 4 R https://two.test:PORT/` gives `curl: (28) Connection timed out after N milliseconds`
2. `curl -sS -v -k --http3 --connect-timeout 3 R https://two.test:PORT/` gives `curl: (28) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`
3. `curl -sS -v -k --http3 -m 4 https://127.0.0.1:PORT/` gives `curl: (28) Failed to connect to 127.0.0.1:PORT after N ms: Could not connect to server`
4. `curl -sS -v -k --http3 --connect-timeout 3 https://127.0.0.1:PORT/` gives the same line as 3

For commands 1 and 2 curl 8.24.0's -v lines in order are: Trying 127.0.0.1 (twice), Trying 127.0.0.2, Failed to connect to two.test, Trying 127.0.0.2.

## Acceptance criteria

- [x] Notes hold the four commands' output at 200 ms from a native linux-x64 build, naming the build, and each last line is the one above; or a difference is fixed with a unit test that pins it (ADR-0482), inside the quality gates.

## Notes
- 2026-12-28: native AOT linux-x64 build of 2f67a8c361 (`dotnet publish -c Release -r linux-x64` in `mcr.microsoft.com/dotnet/sdk:10.0-noble-aot`), UDP sockets that never answer on 127.0.0.1 and 127.0.0.2, default happy-eyeballs timer. All four last lines and the `-v` line order match curl 8.24.0 (`i81b4u/byo-curl`) run against the same sockets. No code change.
- `R` is `--resolve two.test:18500:127.0.0.1,127.0.0.2`. Last lines of Curl:
  1. `curl: (28) Connection timed out after 4000 milliseconds` (curl: 4001)
  2. `curl: (28) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT` (same)
  3. `curl: (28) Failed to connect to 127.0.0.1:18500 after 125 ms: Could not connect to server` (curl: 101 ms)
  4. `curl: (28) Failed to connect to 127.0.0.1:18500 after 184 ms: Could not connect to server` (curl: 100 ms)
- Lines 1 and 2 had `Failed to connect to two.test` at 146 ms and 124 ms (curl: 165 ms and 101 ms).

## Log

- 2026-12-24: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e41729b2.
- 2026-12-28: Doing -> Done. CI run 52287684612 passed
