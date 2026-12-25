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
completed: 2026-12-23
---
# BL-7102 — List %{certs} for a certificate refused over HTTP/3 as for one refused over TCP

## Goal

A certificate curl refuses after an HTTP/3 handshake still prints in `%{certs}`, if curl 8.24.0 prints it.

## Context

Found while fixing STD-529 (BL-7000, ADR-1713). Read in the code, not measured: `QuicDialer` returns `MultiplexedConnectResult.Failed` with no certificates. Measure curl 8.24.0 `--http3-only` with a certificate for another name and a wrong `--pinnedpubkey` first.

## Acceptance criteria

- [x] A focused unit test in `Curl.Networking.UnitTests` pins the certificate count a refused QUIC connect reports, matching what curl 8.24.0 was measured to print.

## Notes

- Measured with curl 8.24.0 `--http3-only` on Windows and Linux, server sending its certificate and the issuer: another name (exit 60), a wrong pin
  (90) and a refused stapled status (91) each list 2. A chain refused inside the handshake lists 0. `--http3` whose TCP attempt fails too
  lists the 2 the QUIC attempt refused.
- Commit 2d72a7d976. Curl gives the same. `MultiplexedConnectResult.WithPeerCertificates` carries them, as `ConnectResult` does over TCP. Noted in ADR-1713.
- When only the TCP attempt of an `--http3` race lists certificates, those are listed; that case was not measured.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4333f504.
- 2026-12-23: Doing -> Done. CI run 51389200858 passed
