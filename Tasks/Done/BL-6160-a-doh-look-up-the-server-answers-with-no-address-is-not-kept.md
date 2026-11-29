---
id: BL-6160
title: A DoH look-up the server answers with no address is not kept as a negative DNS entry
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6153]
touches: [Curl.Networking.UnitLibrary/DohDnsResolver.cs, Curl.Networking.UnitLibrary/DnsLookupFailure.cs, Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Networking.UnitTests/TcpConnectorTests.DnsCache.cs, Curl.Networking.UnitTests/DohDnsResolverTests.NegativeAnswer.cs, Curl.Networking.UnitTests/DohDnsResolverTests.cs, Curl.Networking.UnitLibrary/DohDnsResolver.HttpsRecord.cs, Record-CurlExchange.ps1]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6160 — A DoH look-up the server answers with no address is not kept as a negative DNS entry

## Goal

With `--doh-url`, a host and port the DoH server answers with no address fails from `Negative DNS entry` from the second transfer on, without another DoH query, as curl 8.22.0 does.

## Context

Measured by BL-6153 on curl 8.22.0 (Git for Windows, ucrt64), with `-s -v --doh-insecure --doh-url https://127.0.0.1:P/dns` and four URLs to one fresh `.invalid` host, the server answering every query NXDOMAIN (`Record-CurlExchange.ps1 -Tls`): one A and one AAAA query in the whole run, and the second and later transfers write `Negative DNS entry`, `Could not resolve host: H`, `Could not resolve: H:P`, `Could not resolve: H` (`http://` and `https://` alike). With `--doh-url https://127.0.0.1:1/dns` (refused) nothing is kept: every transfer looks up again.

`TcpConnector.CachesFailedLookUp` keeps no DoH failure (ADR-1507) because `DohDnsResolver` does not say whether the server answered. Measure an HTTP error status and an undecodable body too. `ReportCachedHttpsRecord` writes HTTPS-RR lines before a cached answer; check them against a negative entry.

## Acceptance criteria

- [x] A test in `Curl.Networking.UnitTests` pins that after a DoH look-up the server answered with no address, the second connect reports `Negative DNS entry` and sends no query.
- [x] A test pins that after a DoH look-up whose requests got no answer, the next connect looks the name up again.
- [x] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Decision and measurements: ADR-1509. curl keeps the entry only when every address query was answered with NXDOMAIN or
  NOERROR with no record; an HTTP error status, an undecodable body, another response code or one such failure beside
  a good answer keeps nothing.
- `DohDnsResolver` reports that as `DnsLookupFailure.DohNoAddress`; its HTTPS-origin resolve now passes the failure
  through, which replaced `TcpConnector.DohEncodingFailureOf`.
- The `HTTPS-RR` lines before a cached negative entry stay (source-derived, ADR-0727): the reference build has no
  HTTPSRR feature, so they cannot be measured. A test pins the order.
- Widened `touches` (no other task in Doing names these): `DohDnsResolver.HttpsRecord.cs` for the pass-through,
  `DohDnsResolverTests.cs` to make the class partial, `Record-CurlExchange.ps1` for `-DohStatus`, `-DohBody` and
  `-DohAaaaResponseCode`.
- Measure-CodeQuality for Curl.Networking.UnitLibrary: 0 failing members. Build clean; fast tests pass (the one
  failure of the first full run was a new test missing `AsksHttpsRecords`, fixed and its project rerun).

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 0662a40b a9d2c83e 93355795 3d836d5e.
- 2026-11-29: Doing -> Done. A DoH look-up the server answers with no address is kept as a negative DNS entry (ADR-1509).
