---
id: BL-7442
title: Write curl 8.24.0's [DNS] line text under --trace-config dns and all
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7442 — Write curl 8.24.0's [DNS] line text under --trace-config dns and all

## Goal

Under `--trace-config dns` and `all`, Curl's `[DNS]` lines read as curl 8.24.0's do.

## Context

Seen in BL-7437 with curl 8.24.0 on Windows and Linux, `-v --doh-url` against a server on the same computer: curl writes
`[DNS] [A+AAAA] created DNS filter for H:P, transport=3` (no `queries=`, no `[DNS] added`), cache lookup,
`hostip_resolv started`, `resolve incomplete` and `still waiting` lines, and `get Nth result` lines. Curl writes the
8.21.0 wording (`DnsFilterTraceEvents.cs`). The lines that depend on curl's poll count cannot match one for one.

## Acceptance criteria

- [x] Notes hold curl 8.24.0's lines, Curl's match them apart from times and poll repeats, and unit tests pin them, inside the quality gates.

## Notes

- 2026-12-27 (BL-7454): the lines listed below as still missing are now written, apart from curl's resolve polls
  (ADR-2001) and poll repeats; see BL-7454's Notes for the evidence. The criterion is ticked on that.

Partly done 2026-12-27; the criterion is not met and stays unticked.

Measured with curl 8.24.0 (Windows reference build and Linux `i81b4u/byo-curl`) against servers on this computer,
`-v --trace-config dns`; `all` writes the same lines with time and ids in front. `[Q]` is `[A+AAAA]`, `[A]` or `[AAAA]`.

Now written as curl 8.24.0 writes them:

- `[DNS] [Q] created DNS filter for H:P, transport=3` (6 over a Unix socket); no `[DNS] added`
- `[DNS] [Q] cf_dns_start host H:P` / `unix-domain-socket PATH:0`, the latter followed by `[DNS] resolved unix://PATH`
- `[DNS] [Q] resolve complete for H:P`, then `[DNS] cached entry for H:P queries=Q`
- `[DNS] [Q] error resolving: N`

Still missing:

- Every name, after `cf_dns_start`: `[DNS] cache lookup H:P queries=Q -> 0 not found` (`found` for a `--resolve` entry).
- An address or `localhost`: `[DNS] [Q] hostip_resolv started -> 0`, `[DNS] cached entry for H:P queries=Q`.
- A looked-up name: `[DNS] [Q] hostip_resolv started -> 81`, then per poll `cache lookup`, `[DNS] [Q] resolve
  incomplete, responses=-, ongoing=2 for H:P`, `[DNS] [Q] still waiting Nms for AAAA result`, `Curl_conn_connect(block=0)
  -> 0, done=0`; under `--doh-url`, `[DNS] [DoH] probe done` and `cached entry` twice around `resolve complete`.
  The Linux build resolves a system name with c-ares and writes its own `ares:` lines there.
- `[DNS] get Nth result for H:P, family=F, dns=1` (F is AF_INET 2 or AF_INET6: 23 on Windows, 10 on Linux; 1 over a Unix
  socket) as happy eyeballing asks for addresses. One IPv4 address: `0th F6`, `0th 2`, `Trying`, `1th 2`, `0th F6`
  (twice), and after `connect to ... failed`: `0th F6`, `1th 2`. `::1` then `127.0.0.1`: `0th F6`, `Trying`, `0th 2`
  (twice), `done=0`, failed, `0th 2` (twice), `Trying`, `1th 2`, `1th F6` (twice), `done=0`, failed, `1th F6`, `1th 2`.
- `[DNS] [1] destroy async` after `connected filter chain below` on a successful DoH connect.

The fix also touched `CommandLine/Output` (`DohSubTransferEvents`) and `Curl.Console` (`MultiStateTraceEvents`).
Networking 7804 and Console 4045 tests passed; gates 0 failing on Networking, Output and Console with consumer suites.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d474ff45.
- 2026-12-27: Doing -> Done. CI run 52143921972 passed
