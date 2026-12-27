---
id: BL-7454
title: Write curl 8.24.0's [DNS] cache look-up, resolver and get-result lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7454 — Write curl 8.24.0's [DNS] cache look-up, resolver and get-result lines

## Goal

Under `--trace-config dns` and `all`, Curl writes the `[DNS]` lines curl 8.24.0 writes that BL-7442 left out.

## Context

BL-7442 changed the wording of the lines Curl already wrote. Its Notes list the lines still missing, as measured: `cache lookup`, `hostip_resolv started`, the poll lines, the DoH `probe done` lines and `get Nth result` as happy eyeballing asks for addresses. Split it further if one run cannot take all of it.

## Acceptance criteria

- [x] The lines in BL-7442's "Still missing" list are written, apart from times and poll repeats, and unit tests pin them, inside the quality gates.

## Notes

- 2026-12-27: written as measured in BL-7442's Notes: `cache lookup` (found and not found), `hostip_resolv started`,
  `cached entry`, DoH `probe done`, `[1] destroy async` on a successful connect, and `get Nth result`
  (`DnsAddressRequestTrace`). curl's resolve polls, and the lines that come only from them, are not written (ADR-2001);
  a request curl repeats on every pass of its loop is written once.
- Pinned by `DnsAddressRequestTraceTests` and the filter trace tests; the composed DoH test's lines follow curl's order.
  Networking 7893, Engine 3751 and Console 4089 tests ran with none failing; the Networking gates have 0 failing members
  with the consumer suites; format clean on the four projects touched. The native binary was not rebuilt and compared.
- Not measured, so not written: the request lines of a successful Unix socket connect and of a name with several
  addresses of one family beyond what the same rules give.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 54191eb1.
- 2026-12-27: Doing -> Done. CI run 52143921972 passed
