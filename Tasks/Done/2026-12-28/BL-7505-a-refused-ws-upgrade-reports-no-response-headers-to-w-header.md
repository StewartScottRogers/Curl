---
id: BL-7505
title: A refused ws upgrade reports no response headers to -w %header{} and %header_json
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7505 — A refused ws upgrade reports no response headers to -w %header{} and %header_json

## Goal

A ws upgrade the server refuses gives -w %header{name} and %header_json the response's headers, as curl 8.24.0 does.

## Context

Found in BL-7456 (2026-12-27). Over ws, for a reply `200` with `X: ab` and `Content-Length: 0`, `-w '[%header{x}|%{header_json}|%{num_headers}]'` prints `[ab|{"x":["ab"],...}|2]` with curl 8.24.0 and `[|{}|2]` with Curl. -D, -v and --trace match.

## Acceptance criteria

- [x] The line above prints as curl 8.24.0 prints it, measured with `Record-CurlExchange.ps1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Measured with curl 8.24.0 (Windows) and Record-CurlExchange.ps1: 200, 404, interim, cut, no-colon, 301 and 101 replies now print the same.
- A 101's headers still count only towards %{num_headers}; %{header_json} shows none, as curl.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 60e4bc7b 1d8582bd c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52256631712 passed
