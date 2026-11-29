---
id: BL-6168
title: Report [DNS] error resolving 5, not 6, for an unresolved proxy under --trace-config dns
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6161]
touches: [Curl.Networking.UnitLibrary/DnsFilterTraceEvents.cs, Curl.Networking.UnitTests/DnsFilterTraceEventsTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6168 — Report [DNS] error resolving 5, not 6, for an unresolved proxy under --trace-config dns

## Goal

Under `--trace-config dns` a proxy name that does not resolve is reported with exit code 5 in the `[DNS]` filter lines.

## Context

Found by BL-6161: `curl -s -v --trace-config dns -p -x http://t.invalid:3128 http://a.test/` writes `[DNS] [A+AAAA] error resolving: 5` and `[DNS] Curl_conn_connect(block=0) -> 5, done=0` on curl 8.22.0 (ucrt64, a debug build); Curl writes `6` in both. See `DnsFilterTraceEvents`; check the forward proxy path too.

## Acceptance criteria

- [ ] A test pins `5` in the `[DNS]` error lines for an unresolved proxy and `6` for an unresolved host.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c16d01f6.
