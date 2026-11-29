# ADR-1478 — An extended protocol that times nothing itself reports its setup and first body write

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation

## Context

A handler that times nothing itself gets its timings from the engine
(`EndPointReportingProtocolHandler`), which stamps `%{time_pretransfer}` and
`%{time_starttransfer}` at the end of the transfer, as measured for curl's own schemes
(BL-515, BL-5493). For an extension's receive that waits for a message and is ended by `-m`,
that reads as a setup that took the whole limit: a NATS receive measured
`pt=5.012 st=5.012 t=5.012` for a message that arrived at 2.5 s (EXT-097, BL-6094). curl has
no such scheme, so there is nothing to match; `-w`'s documentation of the two variables is the
specification.

## Decision

For a URL whose scheme curl does not serve, and a handler that reports no timings:

- `%{time_pretransfer}` is when the first connection was set up: its TLS handshake completed,
  else it connected (a UDP channel: it opened). A connect that never completed leaves the end.
- `%{time_starttransfer}` is the first write of at least one byte to the transfer's body output,
  which `TransferContextFactory` wraps in a `FirstWriteStampingStream` for such a URL. With no
  write, a successful transfer (a send only) reports the end and a failed one none.

Both hold for a successful transfer as well as one `-m` or a failure ended, so one scheme's
two outcomes read alike. curl's own schemes are unchanged.

## Why

The stamp is on the output stream, not a handler hook, so every extension has it with no code
of its own, as ADR-0119 does for end points. A progress report would be missed by a handler
that makes none.
