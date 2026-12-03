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
completed:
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

- [ ] `ConnectionNumberingParallelTests` pins that transfers joining an existing HTTP/2 connection take no connection number, so four connections are numbered 0, 1, 2 and 3.
- [ ] `%{conn_id}` shows the same numbers as the trace does, with a test.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for the test projects the change can affect.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 59a42563 4f6e3fd9 cce4c1c2.
