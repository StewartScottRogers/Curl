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
completed:
---
# BL-6801 — Could not resolve proxy names the punycoded host, as curl 8.24.0

## Goal

`Could not resolve proxy:` names the proxy host as punycode, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `peer: extract host name punycoded [127]`. Measured 2026-12-16: `-x http://bücher.example http://example.invalid/` prints `curl: (5) Could not resolve proxy: xn--bcher-kva.example` in curl 8.24.0 and `... proxy: bücher.example` in Curl; an already punycoded host prints the same in both. See `TcpConnector.ConnectEntry.cs` and `DnsFilterTraceEvents.cs`.

## Acceptance criteria

- [ ] Exit 5 text uses the IDNA ASCII form for a non-ASCII proxy host; the `-v` host lines use it where curl does (measure `-v` first).
- [ ] A focused unit test in Curl.Networking.UnitTests pins it.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 770aec47 8c6a9bc4 5f6ca825.
