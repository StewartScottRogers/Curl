---
id: BL-6801
title: Could not resolve proxy names the punycoded host, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectEntry.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6801 — Could not resolve proxy names the punycoded host, as curl 8.24.0

## Goal

`Could not resolve proxy:` names the proxy host as punycode, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `peer: extract host name punycoded [127]`. Measured 2026-12-16: `-x http://bücher.example http://example.invalid/` prints `curl: (5) Could not resolve proxy: xn--bcher-kva.example` in curl 8.24.0 and `... proxy: bücher.example` in Curl; an already punycoded host prints the same in both. See `TcpConnector.ConnectEntry.cs` and `DnsFilterTraceEvents.cs`.

## Acceptance criteria

- [x] Exit 5 text uses the IDNA ASCII form for a non-ASCII proxy host; the `-v` host lines use it where curl does (measure `-v` first).
- [x] A focused unit test in Curl.Networking.UnitTests pins it.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Measured 2026-12-16 with curl 8.23.0 (Schannel, WinIDN): `-v -x http://bücher.example http://example.invalid/` prints both `Could not resolve proxy:` lines and `Could not resolve: xn--bcher-kva.example:80` punycoded, so `ReportNotResolved` (TcpConnector.ResolveFailure.cs) punycodes a proxy's name (message and `-v` lines) through `ConnectToMappings.IdnForm`; a name IDNA cannot convert stays as typed. The text is the same on libidn2 and WinIDN for bücher.example. Tests: ProxyUnicodeNameResolutionFailureTests. Measured from Curl.Networking.UnitTests only: the seven failing members are in other files (KerberosKdcProxyHttpsTransport, DohDnsResolver, PooledConnection, QuicDialer, ConnectionCache, TcpConnector.DnsCache, TerminalPemPassPhrasePrompt) reached by other test projects; none is changed here.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 770aec47 8c6a9bc4 5f6ca825.
- 2026-12-16: Doing -> Done. A proxy typed in Unicode is named by its punycode form in exit 5 and -v lines, as curl 8.24.0
