---
id: BL-7072
title: Send uploads over 64 KiB through an HTTP/2 proxy tunnel
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/Http2ProxyTunnelConnection.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7072 — Send uploads over 64 KiB through an HTTP/2 proxy tunnel

## Goal

An upload larger than the 64 KiB HTTP/2 window through `--proxy-http2` succeeds, as in curl 8.24.0, and one whose tunnel is reset fails with curl's exit code.

## Context

Found and measured while fixing BL-6979: Curl exits 2 with `another read operation is pending`, because the write waits for a window update while a read is already running; curl succeeds.

## Acceptance criteria

- [ ] A 1 MB upload through an HTTP/2 proxy tunnel arrives whole with exit 0, for http and https targets.
- [ ] A tunnel reset during the upload gives curl 8.24.0's exit code.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c15db578 799f64d3 c271975f efc6e1b7.
