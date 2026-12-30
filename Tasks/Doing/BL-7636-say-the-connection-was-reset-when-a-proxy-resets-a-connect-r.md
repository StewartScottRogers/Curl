---
id: BL-7636
title: Say the connection was reset when a proxy resets a CONNECT reply after its first line, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7636 — Say the connection was reset when a proxy resets a CONNECT reply after its first line, as curl does

## Goal

A CONNECT reply the proxy resets after its first line gives curl 8.24.0's message.

## Context

Found beside BL-7632. Measured 2026-12-29, curl 8.24.0 Windows build (Linux not measured): `HTTP/1.1 200 OK\r\nX: a\r\n b` held 500 ms and then reset (`Record-CurlExchange.ps1 -HoldOpenMilliseconds 500 -ResetAfterResponse`) is exit 56 `Recv failure: Connection was reset` in curl and `Proxy CONNECT aborted` in Curl; `-D` output and write-outs are the same. See `HttpProxyTunnel.ResetBeforeFirstLineEnded`, whose rule (STD-262) was measured with a reset sent at once, so timing may matter.

## Acceptance criteria

- [ ] - [ ] A reset after the first line, both at once and after curl has read the bytes, is measured with curl 8.24.0 on Windows and Linux, and Curl's exit code, `-D` output and stderr are the same; a unit test pins each.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 865f675f c271975f efc6e1b7.
