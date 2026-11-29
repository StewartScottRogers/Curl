---
id: BL-6160
title: A DoH look-up the server answers with no address is not kept as a negative DNS entry
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6153]
touches: [Curl.Networking.UnitLibrary/DohDnsResolver.cs, Curl.Networking.UnitLibrary/DnsLookupFailure.cs, Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Networking.UnitTests/TcpConnectorTests.DnsCache.cs, Curl.Networking.UnitTests/DohDnsResolverTests.NegativeAnswer.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6160 — A DoH look-up the server answers with no address is not kept as a negative DNS entry

## Goal

With `--doh-url`, a host and port the DoH server answers with no address fails from `Negative DNS entry` from the second transfer on, without another DoH query, as curl 8.22.0 does.

## Context

Measured by BL-6153 on curl 8.22.0 (Git for Windows, ucrt64), with `-s -v --doh-insecure --doh-url https://127.0.0.1:P/dns` and four URLs to one fresh `.invalid` host, the server answering every query NXDOMAIN (`Record-CurlExchange.ps1 -Tls`): one A and one AAAA query in the whole run, and the second and later transfers write `Negative DNS entry`, `Could not resolve host: H`, `Could not resolve: H:P`, `Could not resolve: H` (`http://` and `https://` alike). With `--doh-url https://127.0.0.1:1/dns` (refused) nothing is kept: every transfer looks up again.

`TcpConnector.CachesFailedLookUp` keeps no DoH failure (ADR-1507) because `DohDnsResolver` does not say whether the server answered. Measure an HTTP error status and an undecodable body too. `ReportCachedHttpsRecord` writes HTTPS-RR lines before a cached answer; check them against a negative entry.

## Acceptance criteria

- [ ] A test in `Curl.Networking.UnitTests` pins that after a DoH look-up the server answered with no address, the second connect reports `Negative DNS entry` and sends no query.
- [ ] A test pins that after a DoH look-up whose requests got no answer, the next connect looks the name up again.
- [ ] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 0662a40b a9d2c83e 93355795 3d836d5e.
