---
id: BL-7179
title: Fix fitness finding EXT-279: `dns://` over QUIC does not try a name's next address, and a closed port on Linux is not exit 7
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/Quic/DnsQuicTransport.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/Udp/DnsUdpTransport.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/WebTransportQuicDialer.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/DatagramAddressWalk.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7179 — Fix fitness finding EXT-279: `dns://` over QUIC does not try a name's next address, and a closed port on Linux is not exit 7

## Goal

Finding EXT-279 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-279 [Medium] (new): `dns://` over QUIC does not try a name's next address, and a closed port on Linux is not exit 7

- **Severity / confidence:** Medium, Confirmed. 2x on each platform, against a real server.
- **Area / platforms:** dns with `--dns-transport quic`. Windows and Linux.
- **Set-up:** `adguard/dnsproxy:v0.86.0` with DNS over QUIC on 127.0.0.1:P/udp only, nothing on `::1`.
- **Repro:**
  1. `curl -q -sS -m 20 -k --resolve "mydns:P:[::1],127.0.0.1" --dns-transport quic dns://mydns:P/example.com`
  2. `curl -q -sS -m 45 -k --dns-transport quic dns://127.0.0.1:P2/example.com`, where P2 is a closed port
- **Expected:** the first moves on to 127.0.0.1 and exits 0. The second exits 7 at once. The port's own BL-6668 set this rule: "A refused or unreachable address moves on to the next one", and "a closed UDP port exits 7 for dns and webtransport".
- **Actual:**
  - First: Windows exits 7, `Failed to connect to mydns:P`. Linux exits 55 after about 11 s, `ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT` (28 with a shorter `-m`).
  - Second: Windows exits 7. Linux exits 55 with the same text.
- **Control:** the first command works with udp, tcp and tls, and for coaps and webtransport. QUIC works when 127.0.0.1 is the only address.
- **Likely source:** `DnsQuicTransport.ExchangeAsync` opens one channel and never walks the addresses. `DnsUdpTransport` and `WebTransportQuicDialer` use `DatagramAddressWalk`.
- **Acceptance check:** the first command exits 0 with the answer, and the second exits 7 promptly, on both platforms.
- **Also seen by a second reviewer** with `localhost` resolving to `::1` first: `curl --cacert ca.pem --dns-transport quic dns://localhost:P/a.test` exits 7 on Windows and 55 on Linux.

## Acceptance criteria

- [x] EXT-279's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `DnsQuicTransport` opened one channel, never walked the resolved addresses, and left its socket unconnected, so Linux never saw the refusal. It now connects the socket and walks with `DatagramAddressWalk`, as the UDP transport does. No ADR: it applies BL-6668's rule.
- Acceptance check run against a local DoQ mock (the test project's QUIC server over UDP, IPv4 only) on Windows (`dotnet run`) and Linux (self-contained linux-x64 publish in WSL): first command exit 0 with the answer; second exit 7, curl reporting 230 ms and 290 ms. Not run against `adguard/dnsproxy`.
- `--dns-over-quic` is not covered: `DnsOverQuicResolver` (Curl.Extension.EncryptedDns) has its own connect code, which neither connects the socket nor tries the next address (read, not measured). Filed as its own task.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 20431ec7 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
