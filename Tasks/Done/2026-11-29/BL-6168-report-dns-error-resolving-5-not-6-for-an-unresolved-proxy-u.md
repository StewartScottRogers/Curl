---
id: BL-6168
title: Report [DNS] error resolving 5, not 6, for an unresolved proxy under --trace-config dns
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6161]
touches: [Curl.Networking.UnitLibrary/DnsFilterTraceEvents.cs, Curl.Networking.UnitTests/DnsFilterTraceEventsTests.cs, Curl.Networking.UnitLibrary/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6168 — Report [DNS] error resolving 5, not 6, for an unresolved proxy under --trace-config dns

## Goal

Under `--trace-config dns` a proxy name that does not resolve is reported with exit code 5 in the `[DNS]` filter lines.

## Context

Found by BL-6161: `curl -s -v --trace-config dns -p -x http://t.invalid:3128 http://a.test/` writes `[DNS] [A+AAAA] error resolving: 5` and `[DNS] Curl_conn_connect(block=0) -> 5, done=0` on curl 8.22.0 (ucrt64, a debug build); Curl writes `6` in both. See `DnsFilterTraceEvents`; check the forward proxy path too.

## Acceptance criteria

- [x] A test pins `5` in the `[DNS]` error lines for an unresolved proxy and `6` for an unresolved host.

## Notes

- Measured with curl 8.22.0 (ucrt64, a debug build) under `-s -v --trace-config dns` against
  `t.invalid`: `-p -x http://`, `-x http://` (three URLs, so the negative cache entry too),
  `-x socks5h://` and `--proxy1.0` to an `https://` origin all write `error resolving: 5`,
  `-> 5, done=0` and `filter returned 5`, and exit 5. So the forward proxy path needed it too.
- `DnsFilterTraceEvents` takes the code from the `Could not resolve proxy:` line that precedes
  the filter's lines, so `TcpConnector` needed no change; every other failed resolve stays 6.
  No ADR: this only matches measured curl.
- Added `Curl.Networking.UnitLibrary/CLAUDE.md` to `touches` (no task in Doing names it) for one
  sentence stating the behaviour.
- Pinned by `ReportInfo_AnUnresolvedName_ReportsExit5ForAProxyAnd6ForAHost` and
  `ReportInfo_ANegativeCacheEntry_EndsWithExit5ForAProxyAnd6ForAHost`; platform-neutral.
- Build clean, fast tests green, `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary`:
  0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c16d01f6.
- 2026-11-29: Doing -> Done. Under --trace-config dns an unresolved proxy's [DNS] lines say exit 5; an unresolved host's stay 6.
