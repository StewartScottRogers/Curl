---
id: BL-6249
title: Number -Z HTTP/2 connections 0, 1, 2, 3 in --trace-config ids as curl does, not 0, 8, 16, 24
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/ConnectionCache.cs, Curl.Networking.UnitLibrary/TcpConnector.ConnectEntry.cs, Curl.Protocol.Abstractions.UnitLibrary/ConnectionNumberSequence.cs, Curl.Networking.UnitTests/ConnectionNumberingParallelTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6249 — Number -Z HTTP/2 connections 0, 1, 2, 3 in --trace-config ids as curl does, not 0, 8, 16, 24

## Goal

Under `-Z`, the connection numbers `--trace-config ids` prints run 0, 1, 2, 3, as curl numbers them,
not 0, 8, 16, 24.

## Context

The BL-6234 lane saw this on 2026-12-02. It ran a 30-URL `-Z` HTTP/2 download against the STD-274
lighttpd server (`MAX_CONCURRENT_STREAMS` 8), with `--trace-ascii <file> --trace-config ids`. Curl
opened four connections and numbered them `#0`, `#8`, `#16` and `#24`. The reference curl (WSL
Ubuntu curl 8.18.0, nghttp2) numbers its connections `#0`, `#1`, `#2` and `#3`.

The likely cause: every transfer, or every attempt to share a connection, takes a number from
the counter, including the ones that then join a connection that already exists. The counters
are in `ConnectionCache.NumberNextConnection`, `TcpConnector.TakeConnectionNumber` and
`ConnectionNumberSequence`. curl numbers a connection only when it creates one
(`conn->connection_id = data->state.conn_cache->next_connection_id++`, in `lib/url.c` /
`lib/conncache.c` at `curl-8_23_0`).

The same counter feeds `%{conn_id}`, so check that write-out too.

## Acceptance criteria

- [x] `ConnectionNumberingParallelTests` pins that transfers joining an existing HTTP/2 connection take no connection number, so four connections are numbered 0, 1, 2 and 3.
- [x] `%{conn_id}` shows the same numbers as the trace does, with a test.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for the test projects the change can affect.

## Notes

- Cause (not the pool's counters; they were already right): the `--trace-ids` marker's connection id was taken at a transfer's
  first event. A transfer that joins an HTTP/2 connection reports `Multiplexed connection found` before it has one, so it took
  the next `%{conn_id}` for that marker and then overwrote it with the joined connection's at `ReportConnectionReused`. Each
  connection's 7 joiners burned 7 ids: 0, 8, 16, 24 for 8 streams per connection.
- Reference measured (WSL Ubuntu curl 8.18.0 OpenSSL/nghttp2, `-Z --http2-prior-knowledge`, 20 URLs to the STD-274 lighttpd
  image): `[0-0] Established connection`, then every joiner `[N-x] Multiplexed connection found`, and `[19-0] Connection #0 ...
  left intact`: no joiner takes a connection id, and the line is marked `x`.
- Fix: `ConnectionIdRecordingTransferEvents` reports `Multiplexed connection found` and `MAX_CONCURRENT_STREAMS reached, skip (N)`
  with `RunningTransferState.IsChoosingConnection` set; the trace-ids connection id then reads the transfer's id, `x` when it
  holds none, and takes none (`CurlCommandRunner.TransferEvents.cs`). Curl on the same server: joiners `[N-x]`, the next
  opener `[8-1]`, ids 0 then 1.
- Tests: `ConnectionNumberingParallelTests` (Curl.Networking.UnitTests: 30 transfers at 8 streams per connection open
  connections numbered 0, 1, 2, 3; a joiner takes none); `CurlCommandRunnerHttp2MultiplexingTests` six URLs at 2 streams per
  connection give `%{conn_id}` 0,0,1,1,2,2 and joiner lines `[N-x]`, and fails without the fix; `ConnectionIdRecordingTransferEventsTests`
  pins the flag.
- Quality: Measure-CodeQuality.ps1 -Library Curl.Console, 0 failing members (Networking library code unchanged, tests only).
- Ran: Curl.Networking.UnitTests 5226 passed, Curl.Console.UnitTests 3620 passed, Curl.Conformance.UnitTests 4473 passed (fast); whole
  solution `dotnet build` 0 warnings, 0 errors.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 59a42563 4f6e3fd9 cce4c1c2.
- 2026-12-03: Doing -> Done. Joiners of a multiplexed connection take no conn id for the trace marker; -Z HTTP/2 connections number 0,1,2,3, measured against curl 8.18.0
