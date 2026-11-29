# ADR-1509: `TcpConnector` keeps a DoH look-up the server answered with no address

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6160
- Decided by Claude under Stewart's delegation

## Context

ADR-1507 left a DoH look-up's failure uncached, because `DohDnsResolver` did not say how the DoH
server had answered.

Measured on 2026-11-29 on the reference build (Git for Windows ucrt64, curl 8.22.0, Schannel) with
`Record-CurlExchange.ps1 -NoServer -DohPort P` and `-s -v --doh-insecure --doh-url
https://127.0.0.1:P/dns` and three transfers to one fresh `.invalid` host. "Kept" is one query per
type in the run and `Negative DNS entry` from the second transfer on; "not kept" is every transfer
querying again.

| Answer to the A query | Answer to the AAAA query | Result |
|---|---|---|
| NXDOMAIN | NXDOMAIN | kept |
| NOERROR, no record | NOERROR, no record | kept |
| NXDOMAIN | NOERROR, no record | kept |
| NXDOMAIN (`-4`, no AAAA query) | - | kept |
| FORMERR, SERVFAIL, NOTIMP or REFUSED | the same | not kept |
| NXDOMAIN or NOERROR, no record | SERVFAIL | not kept |
| SERVFAIL | NXDOMAIN or NOERROR, no record | not kept |
| HTTP status 503 | HTTP status 503 | not kept |
| a body that is not a DNS message | the same | not kept |

ADR-1507 had measured a refused DoH port: not kept.

## Decision

- `DohDnsResolver` reports `DnsLookupFailure.DohNoAddress` when no address was found and every
  address query it sent was answered with a decoded answer or NXDOMAIN. The message stays the plain
  `Could not resolve host: H`.
- `TcpConnector` keeps such a look-up as a negative entry at once, and no other DoH one.
- The HTTPS (type 65) query's answer plays no part. For an `https://` origin the cached connect
  writes `Hostname H was found in DNS cache` and its `HTTPS-RR` line before `Negative DNS entry`, as
  ADR-0727 already does for a cached answer. That order is derived from curl 8.22.0's source (the
  HTTPS answer is a cache entry of its own, kept whether or not it held a record), not measured: the
  reference build has no `HTTPSRR` feature, sends no HTTPS query and writes no such lines.

## Consequences

`-v` for repeated transfers through `--doh-url` to a name that does not exist matches the reference
build, and the DoH server is asked once. This amends ADR-1507's "no DoH one".
`Record-CurlExchange.ps1` gains `-DohStatus`, `-DohBody` and `-DohAaaaResponseCode` for these
measurements.
