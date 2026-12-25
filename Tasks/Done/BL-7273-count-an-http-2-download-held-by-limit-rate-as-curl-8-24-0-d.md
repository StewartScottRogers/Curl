---
id: BL-7273
title: Count an HTTP/2 download held by --limit-rate as curl 8.24.0 does at a timeout (STD-571)
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Transfer/Core/Curl.Core.UnitLibrary/RateLimitedStream.cs, Transfer/Core/Curl.Core.UnitTests/RateLimitedStreamTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IUnsplitWriteStream.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-25
---
# BL-7273 — Count an HTTP/2 download held by --limit-rate as curl 8.24.0 does at a timeout (STD-571)

## Goal

`%{size_download}`, the timeout message and the output file say what curl 8.24.0 says.

## Context

Measured in BL-7208 (2026-12-23, build at 46cb3acc6e) against curl 8.24.0 and a loopback stand-in. h2c mock: HEADERS 200 with `content-length: 300000`, then DATA frames of 16384 bytes as the windows allow. `curl -sS -m 3 --http2-prior-knowledge --limit-rate 1K -o out -w "%{size_download}" http://127.0.0.1:P/`. curl: counter and message 8192, `out` 8192 bytes. Curl: counter and message 16384, `out` 4096 bytes. Windows (twice) and Linux alike. The finding's own check (they agree, upload not 0) passes. Not checked: other frame sizes and rates.

## Acceptance criteria

- [x] A unit test pins the counter, the message and the bytes written at the timeout.
- [x] The built curl and curl 8.24.0 give the same three numbers for the command above.

## Notes

Measured 2026-12-24, curl 8.24.0 for Windows against a local nginx h2c server (300000 bytes): counter and `out` are 8192 at `-m 3`, 10240 at 10 and 18432 at 18, at `--limit-rate 1K`. curl writes what its first read delivered whole, then 1024 a second. Built Curl gives 8192 / 8192 / 8192 three times at `-m 3`, the same against the `-Http2Frames` recorder mock (16384-byte frame); curl 8.24.0 refuses that mock (exit 16) because it ignores the flow-control window. ADR-1939.

Not matched: 4K, 20K and 100K differ by the sizes of curl's reads (ADR-1939). HTTP/1.1 differs too (curl 3072, Curl 65536 / 4096): BL-7385.

A first version did not take effect (the HTTP/2 stream is wrapped in `HttpFirstByteTimingConnection`), and its unit test waited for a write signal that never came, which hung a filtered test run until it was ended. The test now also ends when the fake server has nothing more to give; Curl itself did not hang.

Gates: `Measure-CodeQuality.ps1` 0 failing members for the Http and Core libraries. `dotnet format --verify-no-changes` is clean for my projects except `Curl.Core.UnitLibrary`, where two files this task does not touch fail: `AltSvc/AltSvcAlpnToken.cs` (whitespace) and `AltSvc/AltSvcDestinationHost.cs` (final newline), last changed by BL-6773.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 052b874a 8df8d56d.
- 2026-12-25: Doing -> Done. CI run 51760544881 passed
