---
id: BL-7437
title: Write no DNS filter lines under --trace-config doh, as curl 8.24.0 writes none
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7437 — Write no DNS filter lines under --trace-config doh, as curl 8.24.0 writes none

## Goal

Under `--trace-config doh` alone, `-v` holds no `[DNS]` line curl 8.24.0 does not write.

## Context

Seen beside BL-7365 on 2026-12-27: `-v --trace-config doh` with a loopback DoH server. The native Curl writes
`[DNS] created DNS filter for ...`, `[DNS] added`, `[DNS] cf_dns_start ...`, `[DNS] resolve complete ...`,
`[DNS] Curl_conn_connect ...` and `[DNS] [1] shutdown async` / `destroy async` lines; curl 8.24.0, on Linux
(`i81b4u/byo-curl:8.24.0`) and on Windows, writes none of them. BL-1180 turned the DoH lines on under `dns`, `doh` or
`all`; measure which of those turns the `[DNS]` lines on in curl 8.24.0 before changing anything.

## Acceptance criteria

- [x] curl 8.24.0 is measured under `--trace-config doh`, `dns` and `all`, and Curl writes `[DNS]` lines for the same ones.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured 2026-12-27 against loopback servers, curl 8.24.0 on Windows and Linux, `-v --doh-url`: `doh` writes no `[DNS]`
  line; `dns` and `all` do. Native Curl wrote them under all three.
- Fix in `Curl.Engine.UnitLibrary`, not Networking: `TracesDns` no longer counts `doh`; the new `TracesResolver` still
  gives the DoH resolver the transfer's events under it. ADR-0356 amended.
- Engine tests 3733 passed, gates 0 failing with the consumer suites. `dotnet format` is clean for the library; on the
  test project it names only files this task did not change.
- Left as it is: the text of the `[DNS]` lines under `dns` and `all` still differs from 8.24.0 (`[A+AAAA]`, cache and
  poll lines).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 85792fc7 ac9ada50 c271975f.
- 2026-12-27: Doing -> Done. CI run 52100096410 passed
