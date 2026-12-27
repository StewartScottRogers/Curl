---
id: BL-7435
title: Read the response while --limit-rate holds an HTTP/1.1 upload back
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7435 — Read the response while --limit-rate holds an HTTP/1.1 upload back

## Goal

Curl reads what the server answers while `--limit-rate` holds an HTTP/1.1 upload back, and stops the upload at a refusal, as curl 8.24.0 does.

## Context

Found by session lane 3 on 2026-12-27 during BL-7412. Measured on Windows with curl 8.24.0 and Curl (native build), `-sSv -HExpect: --limit-rate 2000 --data-binary @<12000 bytes>`, against a loopback HTTP/1.1 server that reads 1000 bytes of the
body, answers after 1.3 s and then reads on:

- a 413 that keeps the connection: curl writes `HTTP error before end of send, stop sending`, stops (the server gets 4000 bytes) and closes the connection. Curl sends all 12000 bytes before it reads the 413. Both exit 0.
- a 401 answered with `--anyauth`: curl writes `close instead of sending 8000 more bytes` and goes on with a new connection. Curl sends the whole body first and resends on the same connection.

An upload at a limited rate can so go on long after it was refused. Curl reads the response only once a write is held up (ADR-1928), and the wait that keeps the rate (`HttpRequestBodyWriter.WriteBytesAtRateAsync`, and the one for a stream) is none.
`HttpEarlyResponseConnection.AwaitResponseWhileHeldAsync` could wait for the delay as it does for a write.

## Acceptance criteria

- [ ] In the two cases above, with `--data-binary` and with `-T`, Curl stops where curl does, with its `-v` lines, measured against curl 8.24.0 on Windows and Linux; a 200 lets the upload go on.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2377a7c4 40307d67 c271975f.
