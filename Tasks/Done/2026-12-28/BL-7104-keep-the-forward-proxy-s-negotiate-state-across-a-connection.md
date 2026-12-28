---
id: BL-7104
title: Keep the forward proxy's Negotiate state across a connection's requests, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiateProxy.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PoolEntry.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PooledConnection.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-28
---
# BL-7104 — Keep the forward proxy's Negotiate state across a connection's requests, as curl does

## Goal

A second request on one connection to a forward proxy with --proxy-negotiate behaves as curl 8.24.0 does.

## Context

curl keeps `proxy_negotiate_state` on the connection (`lib/http_negotiate.c`, `Curl_output_negotiate`), so after a successful request a second one writes `Curl_output_negotiate, no persistent authentication: cleanup existing context` or sends no header. The port keeps no proxy state across requests (ADR-1707). Read from source only, not measured.

## Acceptance criteria

- [x] Measured curl 8.24.0 `-v` output for two URLs through an accepting Negotiate proxy is pinned by a unit test.

## Notes
- 2026-12-28, session lane 2: fixed, ADR-2020. Two URLs through a mock accepting proxy, crafted service ticket, no KDC: identical to curl 8.24.0, with and without Persistent-Auth. A proxy needing more than one round was not measured.

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c6a75697.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
