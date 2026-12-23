---
id: BL-7102
title: List %{certs} for a certificate refused over HTTP/3 as for one refused over TCP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/MultiplexedConnectResult.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7102 — List %{certs} for a certificate refused over HTTP/3 as for one refused over TCP

## Goal

A certificate curl refuses after an HTTP/3 handshake still prints in `%{certs}`, if curl 8.24.0 prints it.

## Context

Found while fixing STD-529 (BL-7000, ADR-1713). Read in the code, not measured: `QuicDialer` returns `MultiplexedConnectResult.Failed` with no certificates. Measure curl 8.24.0 `--http3-only` with a certificate for another name and a wrong `--pinnedpubkey` first.

## Acceptance criteria

- [ ] A focused unit test in `Curl.Networking.UnitTests` pins the certificate count a refused QUIC connect reports, matching what curl 8.24.0 was measured to print.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4333f504.
