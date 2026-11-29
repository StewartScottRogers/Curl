# ADR-1479: A failed connect of curl's own non-HTTP transfer stamps its phase times at the end

- Status: Accepted. Decided by Claude under Stewart's delegation.
- Date: 2026-11-28
- Task: BL-6097

## Context

A transfer that connected nothing reported `%{time_pretransfer}`, `%{time_posttransfer}`
and `%{time_starttransfer}` as 0.

Measured on Windows with curl 8.22.0 (Schannel),
`-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`:
for `ftp`, `ftps`, `ws`, `wss`, `dict`, `gopher`, `gophers`, `smtp`, `mqtt`, `telnet`,
`imap`, `pop3`, `ldap` and `rtsp`, a transfer ending in exit 5 (unresolved SOCKS proxy), 6,
7 or 28 (`--connect-timeout` and `-m`) before it connects prints all three equal to the
total, give or take a few microseconds. `tftp` does so for exit 6 and 5; once its UDP
channel is open it prints `time_starttransfer` 0 for exit 7.

## Decision

`EndPointReportingProtocolHandler` stamps `RequestReady`, `RequestSent` and
`FirstByteReceived` at the transfer's completion when all of these hold: the exit code is
5, 6, 7 or 28; the transfer opened no connection and no UDP channel through the recording
connectors; the scheme is one curl serves, other than `http` and `https`; and the handler
timed nothing itself.

`%{time_posttransfer}` is included because curl prints it the same way and it comes from
the same report.

## Why

- It is what curl prints.
- `http` and `https` time themselves.
- An extension's scheme has no curl to match; ADR-1478 governs its phases.
- Only the exit codes measured here are stamped. A failed TLS handshake (35) and a
  transfer that connected and then failed are separate behaviours with their own tasks.
