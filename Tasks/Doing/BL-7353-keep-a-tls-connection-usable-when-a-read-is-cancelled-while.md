---
id: BL-7353
title: Keep a TLS connection usable when a read is cancelled while it answers the server
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientStream.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7353 — Keep a TLS connection usable when a read is cancelled while it answers the server

## Goal

A cancelled read of a hand-built TLS connection leaves the connection as it was, also when the cancel falls while the read is answering the server.

## Context

Left over from BL-7336, which keeps the bytes of a record whose read is cancelled. The QUIC receive loop cancels a read whenever one of its timers is due, and a read also writes in these cases. Found by reading the code; none has been seen to happen.

- `Tls13ClientStream`: the answer to a CertificateRequest after the handshake is cancelled part way through sending it.
- `Tls12ClientStream`: a renegotiation is cancelled after its first message, and its handshake is lost.
- Either stream: the fatal alert of a refused record is cancelled. The failure is kept already, so only the alert is lost.

A MASQUE proxy would have to ask for a certificate, or renegotiate, during the tunnel for the first two to matter.

## Acceptance criteria

- [ ] A read cancelled during each of the first two cases above is followed by a read that carries on, or Notes show that it cannot be cancelled there.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: e9b6cb8a 47f88e4b c271975f.
