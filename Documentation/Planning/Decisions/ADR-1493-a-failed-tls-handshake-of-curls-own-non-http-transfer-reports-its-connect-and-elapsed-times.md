# ADR-1493: A failed TLS handshake of curl's own non-HTTP transfer reports its connect and elapsed times

- Status: Accepted. Decided by Claude under Stewart's delegation.
- Date: 2026-11-28
- Task: BL-6100

## Context

A non-HTTP transfer whose TLS handshake failed during the connect reported every time and
`%{num_connects}` as 0.

Measured on Windows with curl 8.22.0 (Schannel) against a loopback server answering plain
text (exit 35) or presenting an untrusted certificate (exit 60), for `wss`, `ftps` and
`https`, `gophers` (35) and `imaps` (60): `%{num_connects}` is 1, `%{time_namelookup}` and
`%{time_connect}` are the connect's, `%{time_appconnect}` is 0, `%{time_pretransfer}`,
`%{time_posttransfer}` and `%{time_starttransfer}` equal `%{time_total}` (give or take a
few microseconds), and `%{remote_ip}` is empty with `%{remote_port}` and `%{local_port}`
-1.

## Decision

- `EndPointRecordingConnector` gives every connect result to
  `ConnectionEndPointRecorder.RecordFailedHandshake`. A result with exit 35 or 60 whose
  timings say the TCP connection opened is counted as a connection that failed after
  opening, and its timings are kept. No end points are recorded.
- `EndPointReportingProtocolHandler` puts those timings on a transfer that reports no
  phases, and for curl's own non-HTTP schemes stamps pretransfer, posttransfer and
  starttransfer at the end, as ADR-1479 does for exits 5, 6, 7 and 28.

## Why

- It is what curl prints.
- The connector's result already carries the timings (`%{time_connect}` of a failed
  `https` transfer comes from them), so no networking or contract change is needed.
- Keying on a recorded failed handshake, not on the exit code alone, leaves a failure
  after a connection opened (a refused `--ssl-reqd` upgrade) as it was.
- `http` and `https` time and count themselves; their reports do not change.
- An extension's scheme gets the connection count and connect timings too, since it shares
  the connect, and keeps ADR-1478's phases.
- Other exit codes of a failed handshake (as 90 or 91) were not measured and are not
  changed.
