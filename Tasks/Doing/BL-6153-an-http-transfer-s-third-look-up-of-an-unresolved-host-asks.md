---
id: BL-6153
title: An HTTP transfer's third look-up of an unresolved host asks the system resolver again instead of saying Negative DNS entry
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Curl.Networking.UnitLibrary/DnsCache.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Networking.UnitTests/TcpConnectorTests.DnsCache.cs, Curl.Networking.UnitTests/DnsCacheTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6153 — An HTTP transfer's third look-up of an unresolved host asks the system resolver again instead of saying Negative DNS entry

## Goal

With the system resolver, the third and later TCP connects to a host and port that does not resolve print curl 8.22.0's `Negative DNS entry` lines without asking the resolver again.

## Context

Measured by BL-6140 on curl 8.22.0 (Git for Windows, ucrt64, threaded resolver) with names never looked up before:
`curl -v http://x.invalid/a http://x.invalid/b http://x.invalid/c` prints `Could not resolve host:` twice and
`Could not resolve: x.invalid:80` for the first two transfers, and for the third `Negative DNS entry`,
`Could not resolve host: x.invalid`, `Could not resolve: x.invalid:80`, `Could not resolve: x.invalid`,
`closing connection #2`. The count is per host and port, the host compared ignoring case.

ADR-0499 measured two transfers only and concluded the system resolver keeps nothing; ADR-1505 records the
three-transfer measurement, and `UdpDatagramConnector` already follows it. `TcpConnector.CachesFailedLookUp`
(`Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs`) caches a failure only for `DnsServerResolver`.
A SOCKS or HTTP proxy's name follows the same count (measured for a SOCKS proxy through `tftp`). Measure DoH
before changing it.

## Acceptance criteria

- [ ] A test in `Curl.Networking.UnitTests` pins that the second connect after a failed look-up through a resolver other than `DnsServerResolver` asks it again, and the third reports `Negative DNS entry` and does not ask.
- [ ] A look-up through `DnsServerResolver` is still cached after its first failure (ADR-0499's tests pass).
- [ ] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 3ae8bc9d 1408dd90 93355795 3d836d5e.
