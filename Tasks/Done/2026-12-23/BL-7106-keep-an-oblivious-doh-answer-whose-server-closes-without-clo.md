---
id: BL-7106
title: Keep an Oblivious DoH answer whose server closes without close_notify
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/Http]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7106 — Keep an Oblivious DoH answer whose server closes without close_notify

## Goal

A complete Oblivious DoH response is used even when its server closes the TLS connection without `close_notify`.

## Context

Found in BL-7088. `ObliviousDohHttpClient.ReadToCloseAsync` reads until the connection ends, and both TLS clients throw
`MissingCloseNotifyException` when it ends without `close_notify`; `ExchangeAsync` catches that as an `IOException` and
drops the response, although `Content-Length` was satisfied.
Measured with `HandBuiltTlsProvider` (a certificate check active): an in-memory server that skipped `ShutdownAsync` gave no
addresses. For `SslStreamConnection` (no check) this was only read in the code.

## Acceptance criteria

- [x] A unit test pins that a response complete by its `Content-Length` or last chunk is used when the connection ends without `close_notify`.
- [x] A unit test pins that a response short of its `Content-Length` still gives no addresses.
- [x] The library stays inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit: `fix(oblivious-doh): BL-7106`. A close without close_notify now keeps a response whole by Content-Length or last chunk; a short or close-delimited one still gives no addresses. Tested over a scripted connection.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 6b52ddbb faa0050a 67b50437.
- 2026-12-23: Doing -> Done. CI run 51358501764 passed
