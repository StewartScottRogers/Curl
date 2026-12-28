---
id: BL-7388
title: Report a connection the server resets on accepting it as curl does on Linux
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Dialing.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7388 — Report a connection the server resets on accepting it as curl does on Linux

## Goal

On Linux a server that accepts a TLS connection and resets it at once ends Curl as it ends curl 8.24.0: exit 35, `Send failure: Connection reset by peer`.

## Context

Measured by session lane 6 on 2026-12-24 on Linux during BL-7357, against a server on the same computer that accepts and closes with a TCP reset: `curl -k https://127.0.0.1:<port>/`, the same with `--cacert`, and the server as an HTTPS proxy, forwarding and tunnelling. curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`) gave exit 35, `Send failure: Connection reset by peer`, in 10 of 10 runs. Curl gave exit 7, `Failed to connect to 127.0.0.1:<port> after N ms: Could not connect to server`, in 10 of 10. On Windows both give exit 35.

Not looked into: the likely cause is that .NET's connect takes the socket's pending error after the reset has replaced the success, where curl has already seen the connect succeed. A cleartext transfer was not measured.

## Acceptance criteria

- [x] Curl gives curl 8.24.0's exit code and message on Linux in each case above, and over cleartext HTTP, where curl is measured first.
- [x] A connect the server refuses stays exit 7.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in c6d1175632 (ADR-1978). Cause: .NET ends the connect with `ConnectionReset` when the reset follows the handshake before the outcome is read; `ResetOnAcceptTcpDialer` counts that connect as made.
- Measured on Linux on 2026-12-26 against a loopback server that accepts and resets: curl 8.24.0 (OpenSSL), 10 runs each, and Curl after the fix, 5 runs each, gave the same answer in all of `https://` with `-k` and `--cacert`, an HTTPS proxy forwarding and tunnelling (35 `Send failure`), `http://` GET and POST, an HTTP proxy forwarding and tunnelling, `ftp://` (56 `Recv failure`), `socks5h` and `socks4a` (97 `Recv failure`) and a refused port (7). Before the fix Curl said 7 in almost every run.
- Networking tests 7680 passed, 39 skipped; gates run (every referencing test project) 0 failing members, none failed; format clean.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: ef62621d 422396a4 b27aeb06 c271975f.
- 2026-12-26: Doing -> Done. CI run 52050918179 passed
