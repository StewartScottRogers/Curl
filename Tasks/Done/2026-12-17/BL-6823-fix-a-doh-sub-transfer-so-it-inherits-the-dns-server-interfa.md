---
id: BL-6823
title: Fix a DoH sub-transfer so it inherits the DNS server, interface and local address options, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Dns.cs, Transfer/Engine/Curl.Engine.UnitTests/EngineCompositionDohDnsOptionsTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6823 — Fix a DoH sub-transfer so it inherits the DNS server, interface and local address options, as curl 8.24.0

## Goal

A DoH sub-transfer resolves the DoH server's own name with the handle's DNS server, interface and local address options, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes). `doh: inherit the CURLOPT_DNS_* options from the mother transfer [82]` (a4f76be3a3): the DoH sub-transfer copies `CURLOPT_DNS_SERVERS`, `DNS_INTERFACE`, `DNS_LOCAL_IP4` and `DNS_LOCAL_IP6` from the transfer that asked. Curl: `EngineComposition.CreateDnsResolver` (`Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Dns.cs` lines 37 to 50) builds the DoH connector with `CreateDohConnector(..., hostResolver: null)`, which resolves the DoH server's name through the `SystemDnsResolver`, and passes `network.DnsServers`, `DnsInterface`, `DnsLocalIPv4` and `DnsLocalIPv6` only to the non-DoH resolver. Not run: read from the code. This affects `--doh-url` with `--dns-servers` on the command line as well.

## Acceptance criteria

- [x] A test in `Curl.Engine.UnitTests` (`EngineCompositionDohDnsOptionsTests.cs`) shows `CreateDnsResolver` with a `DohUrl` and `DnsServers` set resolves the DoH server name through a resolver built from those servers (an injected resolver, no network).
- [x] The same test covers `DnsInterface` and the local IPv4 and IPv6 addresses reaching the DoH connector, as far as the injected seams allow.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

The libcurl option half is `CurlNetworkOptions` (`Hosts/Api/Curl.Api/Options/Transport`): the same engine path serves both.

curl 8.24.0 (a4f76be3a3, `lib/vdns/doh.c`) copies the four options only under `USE_RESOLV_ARES`, so Curl does as its c-ares build: `CreateDnsResolver` builds `DohServerNameResolverOf` (a `DnsServerResolver` over the four options, no -4/-6, as the sub-transfer copies neither) as the DoH connector's host resolver. Where Curl acts as a non-c-ares build (Windows Schannel), the parser already refuses the options, so they never reach the engine: unchanged. Seam: optional `dnsDatagramConnector` on `CreateDnsResolver`. Measured from Curl.Engine.UnitTests only: Measure-CodeQuality -Library Curl.Engine.UnitLibrary, 0 failing members. No upstream case newly passes (none identified).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 68dd97dd 3d04e414 b65a25f1.
- 2026-12-16: Doing -> Done. A DoH sub-transfer resolves the DoH server name with the DNS server, interface and local address options, as curl 8.24.0
