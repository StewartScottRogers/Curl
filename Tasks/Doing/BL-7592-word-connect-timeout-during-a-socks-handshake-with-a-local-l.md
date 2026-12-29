---
id: BL-7592
title: Word --connect-timeout during a SOCKS handshake with a local lookup as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7592 — Word --connect-timeout during a SOCKS handshake with a local lookup as curl does

## Goal

A `--connect-timeout` that ends a SOCKS handshake after a local name lookup gives curl 8.24.0's text.

## Context

Found by the shift-end review (ADR-0710) of 3edc6eb562..d45e8b6375 on 2026-12-29 (types reviewer), by reading; not measured. `ResolveForSocksAsync` reports `ResolvingName` and `Dialling` (`TcpConnector.NameResolution.cs`, about line 96) although TCP to the proxy is open, and nothing restores `HandshakingOverTcp` (`TcpConnector.SocksTunnel.cs`, about line 41). `HttpTransferDeadline` then says `Connection timeout after N ms` instead of `Connection timed out after N milliseconds`. Trigger: `--socks5` or `--socks4` with a name that is not in the DNS cache and a proxy that stalls on its answer. Comes from BL-7551.

## Acceptance criteria

- [ ] curl 8.24.0 is measured with `--socks4`, `--socks5` and `--socks5-hostname` and a stalling proxy, and Curl's text and exit code are the same.
- [ ] Unit tests pin the phase after the lookup.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 5885ff3d 17ad3f95 c271975f efc6e1b7.
