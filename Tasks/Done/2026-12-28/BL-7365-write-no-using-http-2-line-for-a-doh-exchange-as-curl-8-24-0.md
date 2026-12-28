---
id: BL-7365
title: Write no using HTTP/2 line for a DoH exchange, as curl 8.24.0 writes none
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-27
---
# BL-7365 — Write no using HTTP/2 line for a DoH exchange, as curl 8.24.0 writes none

## Goal

A DoH request's -v lines hold no using HTTP/ line curl 8.24.0 does not write.

## Context

BL-7335 (ADR-1938) measured curl 8.24.0 on Windows: no using HTTP/2 or HTTP/3 line for a transfer. DohDnsResolver.Exchange.cs still writes using HTTP/2 in two places; measure a DoH request over h2 with curl 8.24.0 first.

## Acceptance criteria

- [x] Notes hold curl 8.24.0's -v lines for a DoH request over HTTP/2, Curl's match them, and a unit test pins it, inside the quality gates.

## Notes

Measured with curl 8.24.0 on Windows and Linux, `-v --trace-config doh --doh-insecure --doh-url` a loopback Kestrel
server over HTTP/2: after `[DoH] ALPN: server accepted h2`, the certificate lines and `[DoH] Established connection`
comes `[DoH] [HTTP/2] [1] OPENED stream for ...` with no `using HTTP/2` line, then the header lines, `upload completely
sent off`, `Reusing existing https: connection`, stream 3, both responses, `Connection #1 ... left intact` and
`DoH request complete`. Curl wrote one extra line, `[DoH] using HTTP/2`; both places that wrote it are gone and the
native Curl writes none on either platform. A difference seen beside it, `[DNS]` lines under `--trace-config doh`, is
filed as its own task. Gates: `Curl.Networking.UnitLibrary` 100/100, 0 failing members.

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 81038e77.
- 2026-12-27: Doing -> Done. CI run 52096414118 passed
