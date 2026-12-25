---
id: BL-7292
title: Write curl's certificate and verify-result lines under -v for a resumed TLS session
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7292 — Write curl's certificate and verify-result lines under -v for a resumed TLS session

## Goal

Under `-v` a resumed connection prints the lines curl 8.24.0 prints for it.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
`curl -v --cacert root.pem URL URL`, second connection, TLS 1.3 resumed by both. curl prints and Curl does not: `* SSL verify result: 0` after `SSL reusing session`; `* ALPN: deferred handshake for early data using 'http/1.1'.` with `--tls-earlydata`; and after the ALPN line the whole `* Server certificate:` block, `* OpenSSL verify result: 0` and `* SSL certificate verified via OpenSSL.`, taken from the certificate the session holds. With early data curl writes `ALPN: server confirmed to use 'http/1.1'` where Curl writes `ALPN: server accepted http/1.1`, and `SSL sending N bytes of early data` after the ClientHello rather than before it. `%{num_certs}` 0, empty `%{certs}` and `%{ssl_verify_result}` 0 already match.
Before BL-7247 only an `--ssl-sessions` run showed this; now any second connection of a run does. `TlsSessionRecord.PeerCertificate` holds the certificate. The verify result under `-k` (20 for an unknown issuer) is not held in the record; what curl prints for it on a resumed connection is not measured.

## Acceptance criteria

- [x] `curl -v` over a resumed connection prints the same lines as curl 8.24.0, with and without `--tls-earlydata`, and under `-k`.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured by session lane 1 on 2026-12-24 with curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1) against nginx 1.31.11 on Linux, 22 cases; no code was
changed and Curl was not run. The recorded output, the case script and the nginx configuration are in `lane1-work/bl7292` of the session's scratch folder on that computer.

- `SSL reusing session` and then `SSL verify result: N` come before `ALPN: curl offers`. N is hexadecimal: `14` under `-k` for an unknown issuer (code 20). `%{ssl_verify_result}` is 20 there.
- A resumed connection's certificate block has no `Certificate level` lines, but has the `subjectAltName` line (not under `-k`) and a pin's `public key hash`. The verify result under `-k` is `14`,
  followed by ` SSL certificate verification failed, continuing anyway!`.
- With early data the order is `SSL session allows`, `ALPN: deferred handshake for early data using`, `Established connection`, ClientHello, change cipher spec, `SSL sending N bytes of early data`,
  the trust lines, then the server's messages; `ALPN: server confirmed to use` stands where `server accepted` does otherwise.
- When a session is offered and the server does not resume it, curl writes `SSL session not resumed by server, doing full checks` after the ALPN line and before `Server certificate:`,
  over TLS 1.2 and 1.3, with `-k` and with early data.
- A resumed TLS 1.2 connection gave `%{num_certs}` 0 or 1 only as the server resumed it or not. HTTPS proxies were not measured.

Done as one change with BL-7303 and BL-7319 (ADR-1918), because all three change what a resumed handshake reports.

- Compared after the last code change, on Linux, the built Curl with curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1), both against OpenSSL `s_server`: 27 command lines of
  two transfers each, over TLS 1.1, 1.2 and 1.3, for an origin and an HTTPS proxy, with `--cacert`, `-k`, pins, cipher lists, `--tls-earlydata` and servers that forget their sessions.
  The TLS lines of every resumed connection agree with curl's. Early data counts differ by 7 bytes, the length of the longer `User-Agent` of that curl build.
- `SSL session not resumed by server, doing full checks`, which lane 1 found, is written over TLS 1.2 and 1.3, under `-k`, with early data and for a proxy.
- Left as it was: a TLS 1.2 chain refused in a full handshake still traces `Server key exchange (12)` before the alert, which curl does not (BL-7041).
- Not compared: `--ssl-sessions`, which this curl build does not have, and early data the server rejects while it resumes the session.
- Unit tests, Linux and Windows: Networking 7,476 and 7,513 passed, Engine 3,715 and 3,725, Tls 1,634 and 1,634, Output 992 and 993; Abstractions 2,171 on Windows only; none failed.
  Networking's Integration tests: 19 passed on Windows. Format is clean.
- One Windows run of the Networking tests was lost, neither failed nor passed: its test host never started, and session lane 6 ended it after 20 minutes. The figure above is from a new run.
- Gates (`Measure-CodeQuality.ps1`), measured with the tests of every project that uses the changed libraries: Tls and Output no failing member, nor a changed member of Abstractions; Networking four, all in this change.
  They were fixed (one split, three given tests), and a run of Networking's own tests no longer lists them. The eight it lists instead are in files this change leaves alone; the first run, where other projects' tests reach them, listed none.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 71d502ee 47f88e4b c271975f.
- 2026-12-24: Doing -> Backlog. Session lane 6 takes it with BL-7303 and BL-7319, which change the same lines; nothing was changed in the code
- 2026-12-24: Backlog -> Doing. Criteria at claim: 71d502ee 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51723002546 passed
