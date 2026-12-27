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
<<<<<<< HEAD:Tasks/Done/BL-7454-write-curl-8-24-0-s-dns-cache-look-up-resolver-and-get-resul.md
- 2026-12-27: Doing -> Done. CI run 52143921972 passed
=======
- 2026-12-27: native Curl (win-x64 and linux-x64) built and its `[DNS]` lines compared with curl 8.24.0's for a
  resolved name, a `--resolve` entry, a failed look-up, `--doh-url` and `--unix-socket`. Two differences corrected:
  curl asks whether more addresses are left twice after each `Trying` and writes the request that finds a further
  attempt's address twice (the same in 12 runs), and a DoH sub-transfer's `[DoH] [DNS]` lines come only with both
  `dns` and `doh` (`network`, `all`). The successful Unix socket connect matches. What is left different is the resolve
  polls (ADR-2001). Seen beside it, not changed: under `--trace-config network` curl writes about 147 `[DoH]` lines for
  a look-up and Curl 56 (the sub-transfer's other components).
>>>>>>> 90756df999 (fix(trace): BL-7454 match curl 8.24.0's repeated address requests and DoH [DNS] gating):Tasks/Doing/BL-7454-write-curl-8-24-0-s-dns-cache-look-up-resolver-and-get-resul.md
