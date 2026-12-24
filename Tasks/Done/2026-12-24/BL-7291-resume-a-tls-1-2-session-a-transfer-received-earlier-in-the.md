---
id: BL-7291
title: Resume a TLS 1.2 session a transfer received earlier in the same run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionCache.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7291 — Resume a TLS 1.2 session a transfer received earlier in the same run

## Goal

A second connection to a TLS 1.2 server in one run offers the TLS 1.2 session the first one received, as curl 8.24.0 does.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
Two URLs of a TLS 1.2 only server, and two URLs under `--tls-max 1.2`: curl resumes on the second (nginx `reused=r`, `-v` `SSL reusing session`). Curl makes a full handshake both times.
`TlsSessionCache` holds TLS 1.3 records only (`TlsSessionCodec`, `Tls13ProtocolId`); the hand-built client resumes a `Tls12Session` only for an FTP data connection. curl puts a TLS 1.2 session back in its cache after it offers it, and one TLS 1.2 session replaces a peer's TLS 1.3 ones. The peer key of ADR-1877 applies as it is.

## Acceptance criteria

- [x] Two URLs of a TLS 1.2 server in one run, on the hand-built client, resume on the second as curl 8.24.0 does, and a changed port, proxy, trust setting or client certificate makes a full handshake.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in commit 7f86bdd64f. Cause: the run's session cache held TLS 1.3 sessions only, and the hello that offers both versions could carry no TLS 1.2 session.
- `TlsSessionCache` holds one `HeldTls12Session` per peer for the run, under ADR-1877's key and conditions, and offers it again and again. The hello that offers it
  offers TLS 1.3 too, as OpenSSL's does, so an FTP data connection's hello changes in the same way (ADR-1468).
- It is offered for two hours from its full handshake at most, and is never written to a `--ssl-sessions` file: the reference curl has no `--ssl-sessions`, so what
  curl writes for one is not measured (ADR-1877).
- Measured on 2026-12-24 on Linux against `openssl s_server`, 21 cases beside curl 8.24.0: the same exit codes, `%{num_certs}` and `New` or `Reused` from the
  server in each (TLS 1.2 with and without tickets and ALPN, TLS 1.0, `--tls-max 1.2`, `--no-sessionid`, `-Z`, and a changed port, `-k`, cipher list, client certificate,
  pin and `--cert-status`). A changed proxy is pinned by the unit test alone. curl's OpenSSL build takes no TLS 1.2 ticket: it resumes by session ID.
- Two `-v` lines differ, in a full handshake or a resumed one; filed as BL-7319.
- Independent review on 2026-12-24 (session lane 6): safe to release. No way was found for a session to pass a check its server has not passed. It is held only once
  the pin, the host name and the revocation or stapled status have passed, and offered only under the same key.
- Measured again on Linux beside curl 8.24.0 against `openssl s_server`: 17 cases with the same exit code and `New` or `Reused`, the same two `SSLKEYLOGFILE` lines,
  and no secret in `-v` or `--trace-ascii`. A changed proxy was read and unit-tested only.
- One fault found and fixed in 723cc5084e: a server that promised a ticket and sent an empty one had its session offered with that empty ticket, so it was not resumed.
  No check was skipped. Tests added for it, and for a refused server's session not being held.
- Not faults of this change, filed: BL-7325 (a held-up write hides an alert), BL-7326 (no limit on servers held), BL-7327 (handshake message size).

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 213a8e8d 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51589185570 passed
