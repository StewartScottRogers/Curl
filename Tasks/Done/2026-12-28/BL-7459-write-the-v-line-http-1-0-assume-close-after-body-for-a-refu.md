---
id: BL-7459
title: Write the -v line HTTP 1.0 assume close after body for a refused wss upgrade
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUpgradeResponseReader.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7459 — Write the -v line HTTP 1.0 assume close after body for a refused wss upgrade

## Goal

`-v` writes `* HTTP 1.0, assume close after body` when an HTTP/1.0 reply refuses a `wss` upgrade, as curl does.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7041, on Windows against a Schannel build of curl 8.24.0 (Git for Windows), with
a loopback TLS server that answers the upgrade of a `wss://` URL with an HTTP/1.0 response that is not a 101. curl writes the line, Curl does
not. Plain `ws` and the Linux build were not measured. The HTTP handler has the text in `HttpConnectionInfoLines.AssumeCloseAfterBody`;
a protocol library may not reference another, so the ws library needs its own. BL-7047 (other HTTP `-v` differences) does not cover this.

## Acceptance criteria

- [x] For `ws` and `wss`, the `-v` output of an upgrade refused with an HTTP/1.0 reply equals curl 8.24.0's, on Windows and Linux.
- [x] A focused unit test in `Curl.Original.Protocol.Ws.UnitTests` pins the line and its place.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-27 (session lane 5): added `WsHttp10Lines`: the `assume close` line before each HTTP/1.0 status line, and `HTTP/1.0 connection set to keep alive` before such a header (the same gap). ws and wss equal curl 8.24.0 on Windows and Linux.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 917b7105 0196d528 722cb6df c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52158782748 passed
