# ADR-1766: FTP writes the `Established connection` line itself, once it has logged in

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7052

Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0 writes an FTP control connection's `Established connection` line after the login and `PWD`, never
for a refused login and only once under `AUTH`; a `PROT P` data connection's after its TLS handshake, never for
a transfer that stops before data. The connector reports `ConnectionOpenedEvent` as soon as it connects, and
`%{remote_ip}`, `%{conn_id}` and the like are read from that event, so it cannot be delayed or dropped.

The same measurements showed that curl 8.24.0's Windows build accepts an active-mode data connection the server
opens before its `150` at once, as the Linux build does, which BL-6110's order (STD-507) had limited to Linux.

## Decision

- `ConnectionOpenedEvent.IsInfoLineHeld` marks an event whose `-v` and trace line is not written from the event.
  The FTP handler sets it and writes the line as an information line when curl does.
- `ITransferProgress.ReportTransferStarted` is reported by FTP when the connect phase ends, not when TCP connects,
  so `-m` passing in the login says `Connection timed out` and no progress meter is drawn for a failed login.
  This replaces the BL-512 wording, which was measured with curl 8.21.0.
- An early active-mode connection is accepted on every platform; `AcceptsDataConnectionBeforeTransferReply` is gone.

## Consequences

Only FTP holds the line. Other protocols with a login phase keep writing it at connect until they are measured.
