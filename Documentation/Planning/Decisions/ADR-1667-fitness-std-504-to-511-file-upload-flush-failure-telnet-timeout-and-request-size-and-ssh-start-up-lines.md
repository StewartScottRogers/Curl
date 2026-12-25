# ADR-1667: File upload flush failure, TELNET timeout text and request size, and SSH start-up lines as curl 8.24.0

- Status: Accepted
- Date: 2026-12-19
- Decided by Claude under Stewart's delegation (BL-6914, fitness findings STD-504, STD-505, STD-506, STD-511).

## Context

Measured with curl 8.24.0 (`curlimages/curl:8.24.0`, Docker, loopback mocks):

- STD-504: curl writes each `file://` upload chunk at once, so `-T t.txt file:///dev/full` is exit 55
  (`Failed sending data to the peer`, `size_upload` 0) however small the file. Curl's destination stream is
  buffered, so the failure surfaced when the file closed and was reported as exit 23.
- STD-505: `telnet://` with `-m` and a non-empty `-T` file ends `Timeout was reached` after `operation aborted
  by callback`; only an empty upload or none ends `Time-out`.
- STD-506: `%{size_request}` of a telnet session is the upload bytes plus every option-negotiation reply sent
  (a mock sending `IAC DO TTYPE`, `IAC WILL ECHO`, `IAC DO NAWS` gives 10 + 30 = 40).
- STD-511: `sftp -v` starts with `SSH: private key file '<--key or empty>'` before the connect, names the
  backend `openssl compatible`, and prints no `SSH: user '...'` line.

## Decision

- `FileProtocolHandler` flushes the destination after a successful upload and treats a flush failure as the
  failed write curl reports (exit 55, nothing uploaded); only a failing dispose stays exit 23.
- `TelnetProtocolHandler` aborts by callback for every upload except an empty one of declared size;
  `TelnetOutbox` counts the reply bytes the connection took and `%{size_request}` adds them.
- `SshProtocolHandler` writes the `private key file` line before connecting and no `user` line;
  `SshAlgorithmPreferences.OpenSslBackend` is `openssl compatible`, correcting ADR-1663's `OpenSSL` wording.

## Consequences

The Windows and Linux `-v` start-up lines are the same. Per-platform answers needed no new seam: each change
is the same on every platform.