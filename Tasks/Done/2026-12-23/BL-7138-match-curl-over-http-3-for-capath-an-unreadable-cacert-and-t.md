---
id: BL-7138
title: Match curl over HTTP/3 for --capath, an unreadable --cacert and the trust lines of -v
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7138 — Match curl over HTTP/3 for --capath, an unreadable --cacert and the trust lines of -v

## Goal

Over HTTP/3 the trust options and their messages match curl 8.24.0.

## Context

Found in BL-7129, measured on 2026-12-23 with the published Curl and curl 8.24.0.

- Windows, `--http3-only --capath <hashed folder>` alone: curl accepts the server certificate (exit 0), Curl refuses it (exit 60).
- Windows, `--cacert` naming a file that holds no certificate: both exit 77. curl's text is `Failed to connect to <host>:<port> after N ms:
  Problem with the SSL CA cert (path? access rights?)`, Curl's `error adding trust anchors from file: <file>`.
- Linux, `-v`: curl prints `  CApath: /etc/ssl/certs` after the `CAfile` line, Curl does not.
- Windows, `-v`: curl prints `OpenSSL verify result: 0` before `SSL certificate verified via OpenSSL.`, Curl does not.

## Acceptance criteria

- [x] Each of the four differences is closed and pinned by a unit test, or an ADR says why not.
- [x] No certificate curl 8.24.0 refuses becomes accepted.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit 99e4a7aed2. Decision and measurements: ADR-1796. All four differences are closed. Also fixed: an unusable `--crlfile` (exit 82), trying the next address
  after exit 77 or 82, and `%{ssl_verify_result}` when the Windows stores refuse the chain.
- Fifteen option sets were run through curl 8.24.0 and the new build over HTTP/3 on Windows and Linux. What still differs: on Windows `--ca-native`
  with `--capath` (BL-7146), and on Linux the name of the default CA file, which each curl build sets for itself.
- `--capath` alone on Windows now refuses servers that only the Windows stores trust, as curl does.
- The OpenSSL build names `/etc/ssl/certs` beside `--cacert` but does not trust it yet (BL-7145).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 30a59e69 f13a31c5 c271975f.
- 2026-12-23: Doing -> Done. CI run 51375791079 passed
