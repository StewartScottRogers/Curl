---
id: BL-7073
title: Match curl 8.24.0's -v lines and late-close text for --proxy-http2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7073 — Match curl 8.24.0's -v lines and late-close text for --proxy-http2

## Goal

The `-v` output of `--proxy-http2` equals curl 8.24.0's.

## Context

Left over from BL-6979: the lines still use curl 8.18 wording and omit `received GOAWAY`; and on Linux the text differs when the proxy closes after the target's TLS handshake (exit 56 in both).

## Acceptance criteria

- [ ] The `-v` lines of a working tunnel, a refused one and a GOAWAY, and the late-close text on Linux, equal curl 8.24.0's.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: ce92f3e2 c271975f efc6e1b7.
