---
id: BL-7303
title: Report the first handshake's verify result on a resumed TLS session
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/TlsSessionCodec.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7303 — Report the first handshake's verify result on a resumed TLS session

## Goal

Under `-k`, `%{ssl_verify_result}` on a resumed TLS session is the result of the handshake that gave the session, as curl 8.24.0 prints it.

## Context

Found in the review of BL-7247. Measured on 2026-12-24 in Linux containers, curl 8.24.0 (OpenSSL 3.5.10), an OpenSSL 3.5.9 `s_server` with a
certificate no root signs: `curl -k -w '%{ssl_verify_result}' URL URL` prints `20` twice; Curl prints `20`, then `0`. The second transfer
resumes in both. OpenSSL keeps the code in `SSL_SESSION` (`verify_result [5]`), which `TlsSessionCodec` neither writes nor reads, so a
`--ssl-sessions` file (not measured) may lose it too. No check is skipped: without `-k` such a session is never offered.

## Acceptance criteria

- [x] The command above prints `20` twice in the OpenSSL build, and `0` twice when the certificate verifies.
- [x] `TlsSessionCodec` writes and reads `verify_result [5]`, leaving it out when it is 0, as OpenSSL does.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done as one change with BL-7319 and BL-7292 (ADR-1918); the comparison with curl and the test results are in the Notes of BL-7292.

- `%{ssl_verify_result}` and `%{proxy_ssl_verify_result}` print 20 twice under `-k` and `--proxy-insecure`, and 0 twice when the certificate verifies, over TLS 1.2 and 1.3, as curl does.
- `TlsSessionCodec` writes and reads `verify_result [5]`. A session file with another value than 0 is offered only under `-k`; that curl refuses such a connection was read from its source, not measured.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 3fd442aa eacae8ba 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51723002546 passed
