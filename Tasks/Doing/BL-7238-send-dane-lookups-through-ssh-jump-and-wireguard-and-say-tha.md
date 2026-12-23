---
id: BL-7238
title: Send --dane lookups through --ssh-jump and --wireguard, and say that DNS options are not used under them
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/DaneExtension.cs, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/EncryptedDnsExtension.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7238 — Send --dane lookups through --ssh-jump and --wireguard, and say that DNS options are not used under them

## Goal

Under `--ssh-jump` or `--wireguard` no DNS lookup leaves the machine outside the tunnel, and no DNS option is ignored silently.

## Context

Found in BL-7160. Measured on 2026-12-23 on Windows with the fixed build and loopback servers; the released preview.30 does the same.

- `--ssh-jump ... --dane 127.0.0.1:P https://localhost:P/x` sends the TLSA query, which holds the target's name, straight to the resolver by UDP. The TLS connection itself goes through the jump host. `DaneExtension.LookupThrough` builds its own `TcpDialer` and `UdpDatagramConnector`.
- `--ssh-jump ... --dns-over-tls 127.0.0.1:P https://localhost:P/x` never asks the resolver, because the jump host resolves the name. No name leaks, but the option is ignored without a word.

Only read, not measured: `--dane` with `--wireguard` takes the same path; `--dns-over-quic` and `--odoh` build their own dialers too, and are unused under a tunnel for the same reason as `--dns-over-tls`. An SSH channel carries no UDP, so the DANE lookup there has to be DNS over TCP.

## Acceptance criteria

- [ ] With `--dane` and each tunnel option, the resolver sees no direct connection or datagram; a lookup that cannot go through the tunnel fails the transfer.
- [ ] `--dns-over-tls`, `--dns-over-quic` and `--odoh` with a tunnel are used, refused, or documented in the options' help as not used.
- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c9901cbb ae49db23 444116a5 c271975f.
