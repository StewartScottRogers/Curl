---
id: BL-7238
title: Send --dane lookups through --ssh-jump and --wireguard, and say that DNS options are not used under them
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/EncryptedDnsExtension.cs, Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/ObliviousDohExtension.cs, Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpExtension.cs, Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/WireGuardExtension.cs, Extended/Features/QuicMigration/Curl.Extension.QuicMigration.UnitLibrary/QuicMigrationConnectionHook.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineExtensionHooks.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedCurlEngine.cs, Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs, Hosts/Curl/Curl.Console/CurlComposition.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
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

- [x] With `--dane` and each tunnel option, the resolver sees no direct connection or datagram; a lookup that cannot go through the tunnel fails the transfer.
- [x] `--dns-over-tls`, `--dns-over-quic` and `--odoh` with a tunnel are used, refused, or documented in the options' help as not used.
- [x] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in fbf8d2cdbc and 32e2dab702 (ADR-1828). Cause: `--dane` built its own dialers. The host now lends the checks the group's tunnel, and a lookup the tunnel cannot carry fails the transfer with exit 60.
- `--ssh-jump`: preview.30 asked the resolver by UDP directly; now the query arrives through the jump host over TCP, and SERVFAIL ends with exit 60. `--wireguard`: the query reaches the resolver from the peer, over UDP, and SERVFAIL ends with exit 60; `--dane 1.1.1.1 https://ripe.net/` succeeds through the peer.
- A `--doh-url` or `--dns-over-tls` server asked only for the jump host's own name is judged before the tunnel is open, so with `--dane` that lookup is refused (exit 6) and nothing is sent.
- `--dns-over-tls`, `--dns-over-quic`, `--odoh-proxy` and `--doh-url`: with `--wireguard` exit 2 naming both options, as before; with `--ssh-jump` still unused, which the options' help now says.
- Not measured: a successful `--dane` through `--ssh-jump` against a DNSSEC-signed host; the loopback jump server opens no channel to the internet.
- End to end on Windows, against loopback servers, an SSH server and a WireGuard peer built from the test code, rerun after the rebase. Not run on Linux.
- Gates: every member this task changed is at 100% line and branch coverage, complexity at most 10, CRAP at most 30. Measured in Curl.Api, Curl.Console, Curl.Engine, Extension.Abstractions, Dane, EncryptedDns, ObliviousDoh, QuicMigration, SshJump and WireGuard.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c9901cbb ae49db23 444116a5 c271975f.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
