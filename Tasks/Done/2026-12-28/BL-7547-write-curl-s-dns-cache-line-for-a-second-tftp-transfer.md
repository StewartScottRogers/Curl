---
id: BL-7547
title: Write curl's DNS cache line for a second tftp transfer
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests/TftpResolveVerboseLinesTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/DatagramResolution.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/DatagramOpenResultTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Transports.cs, Transfer/Engine/Curl.Engine.UnitTests/DatagramConnectorRunDnsCacheTests.cs, Transfer/Engine/Curl.Engine.UnitTests/EndPointRecordingDatagramConnectorTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/DnsCache.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Transfer/Networking/Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpDatagramConnectorDnsCacheTests.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpDatagramConnectorResolutionTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7547 — Write curl's DNS cache line for a second tftp transfer

## Goal

`-v` shows `Hostname H was found in DNS cache` for a direct `tftp` transfer to a host and port the run has already resolved, as curl 8.24.0 does.

## Context

Found by session lane 6 on 2026-12-28 while measuring BL-7546, with a loopback TFTP server.

- Windows, `-v tftp://127.0.0.1:20711/ok` given two or three times, one after the other or with `-Z`: from the second transfer on, curl writes `* Hostname 127.0.0.1 was found in DNS cache` before `*   Trying ...`. Curl does not.
- Windows, the same with `localhost`: curl writes `* Hostname localhost was found in DNS cache` before `* Host localhost:20711 was resolved.` Curl does not.
- Linux, the numeric address: as on Windows. A repeat by `--retry` shows the line in curl too.
- Curl writes the line through a SOCKS proxy (BL-6136) and for a `--resolve` entry (`TftpTransferEvents.Resolved`).

Where the datagram connector's resolve is cached was not looked into; `touches` is a guess to be corrected.

## Acceptance criteria

- [x] Each case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 285e6fba83, session lane 6, 2026-12-28.
- `tftp`'s datagram connector now answers from the `DnsCache` the TCP connector uses and adds to it, so the second transfer also asks the resolver nothing. `DatagramResolution.IsFromResolveEntry` is now `IsFromDnsCache`.
- A numeric host writes the cache line alone. The Kerberos side queries leave no entry in the cache.
- Measured 2026-12-28 against curl 8.24.0: on Windows the numeric address, `localhost`, `-Z`, `--retry`, `--next` and an `http` transfer to the same host and port before the `tftp` one; on Linux (`curlimages/curl`, and 8.24.0-rc2 on glibc) the numeric address, `-Z` and `--retry`. All equal in these lines. `localhost` was not measured on Linux.
- Difference left, not filed: with `--resolve '*:<port>:<address>'` curl writes `Host *:<port> was resolved.` for `tftp`; Curl names the host. It was so before this change.
- GitHub check 52347211771: every job that ran passed, on this commit's tree before a last rebase that brought only WireGuard and task files. macOS is left out of the checks for now. Measured gates: no member this change touched is outside them.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 53d2beac d85d3d1d c271975f.
- 2026-12-28: Doing -> Done. CI run 52351539555 passed
