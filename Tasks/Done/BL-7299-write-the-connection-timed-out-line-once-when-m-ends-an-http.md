---
id: BL-7299
title: Write the Connection timed out line once when -m ends an --http3 race
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7299 — Write the Connection timed out line once when -m ends an --http3 race

## Goal

`--http3 -m` against a silent server writes one timeout line, as curl does.

## Context

Seen on Windows, 2026-12-24, `--http3 -sSv -k -m 1` with UDP and TCP silent: curl 8.24.0 writes `Connection timed out after 1015 milliseconds` once. Curl writes the line for each attempt (1000, then 980 milliseconds). Error and exit code agree.

## Acceptance criteria

- [x] A unit test pins one line.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Correction: the first push (b7f86b62fa) replaced the race's error with the written timeout line for every exit 28 race. Affected: `--http3` with `--connect-timeout` against a server silent on UDP and TCP (`curl -sS -k --http3 --connect-timeout 0.3 https://127.0.0.1:PORT/`, and the same for `localhost`), whose `curl: (28)` line read `Connection timed out after N milliseconds` instead of curl 8.24.0's `ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`; by the same condition, any exit 28 race whose error was not the timeout line. Exit code and `-v` lines were unaffected. Now only an error that is itself a timeout line is replaced; `ExecuteAsync_Http3RaceEndedByQuicsExpiry_KeepsThatErrorThoughATimedOutLineWasWritten` fails on b7f86b62fa and passes now. Built Curl compared with 8.24.0 on Windows again: both-silent `--connect-timeout` errors and the single `-m` line match.
- Cause: each attempt -m ended reported its own line, the connector's own or the deadline's. Fix: the race's events (`InfoLineStoppingTransferEvents`, once-only prefix) pass the first one on, and the race's error is that line. Built curl on Windows writes one line, as curl 8.24.0 does.
- Gates: no changed member fails (the libraries' other failing members were already there).

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fcb017d3 c271975f.
- 2026-12-24: Doing -> Done. CI run 51641410961 passed
