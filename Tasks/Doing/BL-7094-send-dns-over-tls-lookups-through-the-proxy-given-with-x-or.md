---
id: BL-7094
title: Send --dns-over-tls lookups through the proxy given with -x, or say in the help that they connect directly
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverTls/DnsOverTlsResolverHook.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7094 — Send --dns-over-tls lookups through the proxy given with -x, or say in the help that they connect directly

## Goal

A `--dns-over-tls` lookup goes through the proxy the transfer's proxy options select, or the option's help says it does not.

## Context

Found by reading while fixing BL-6991 (ADR-1701), not measured: `DnsOverTlsResolverHook` builds a `TcpConnector` with no proxy, so `-x socks5://...` does not cover the lookup and the DNS server sees the client's address. No ADR or help text says so. BL-6991 fixed the same fault for Oblivious DoH: the host now lends every resolver hook `ResolverHookServices.SelectProxy`. That selector takes an `http` or `https` URL and a DNS-over-TLS server is `host:port`, so decide which URL stands for it, and whether an HTTP proxy is asked for a tunnel. A proxy that fails must never be replaced by a direct connection. `--dns-over-quic` is UDP, which an HTTP proxy cannot carry: decide it in the same ADR and say it in the help.

## Acceptance criteria

- [ ] With `-x socks5://...`, the `--dns-over-tls` connection appears at the proxy and none reaches the server directly, or the help and an ADR say it connects directly.
- [ ] The help of `--dns-over-quic` says what it does with a proxy.
- [ ] A unit test shows that a proxy that fails leaves the name unresolved with no direct connection.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 656d7046 2c11ed93 99e5bffd c271975f efc6e1b7.
