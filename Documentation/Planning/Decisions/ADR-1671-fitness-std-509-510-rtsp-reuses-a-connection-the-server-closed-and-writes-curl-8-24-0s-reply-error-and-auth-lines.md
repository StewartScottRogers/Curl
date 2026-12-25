# ADR-1671: RTSP reuses a connection the server closed, and writes curl 8.24.0's reply-error and auth `-v` lines

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6916 (STD-509, STD-510)
- Decided by Claude under Stewart's delegation.

## Context

ADR-1650 made `PoolingConnector` ask every idle connection whether its peer closed it, and drop a closed one
with `Connection N seems to be dead, terminating`, because curl 8.24.0 does so for HTTP. The outside fitness
review found RTSP is different: with a server that answers and closes, curl 8.24.0 reuses the connection and the
second request fails.

Measured with `curlimages/curl:8.24.0` on Linux, `nc` answering `RTSP/1.0 200 OK ... hello` and closing, run
inside the same container so the FIN has always arrived before the second URL (3 runs each):

- `rtsp://` twice: `Reusing existing rtsp: connection`, `> CSeq: 0`, `Empty reply from server`, `[52,0]`, every run.
- `http://` twice, same server: `Connection 0 seems to be dead, terminating`, every run.

The reply-error lines (STD-510) were measured against a scripted RTSP server, one port per case:

- `-u a:b` or `--digest -u a:b`: `Server auth using Basic|Digest with user 'a'` before the first `> OPTIONS`;
  `--anyauth` writes none until the 401 is answered.
- `101` with a `200` in the same write: `{ [N bytes data]` (the bytes after the 101's head) before `Empty reply from server`.
- `100 Continue` with `Content-Length: 3`, then `abc` and a `200`: `Invalid status line`, then `< abcRTSP/1.0 200 OK`
  as a head line (also written to the header output, so `-i` shows it), then `closing connection #0`.
- `100 Continue`, then silence, `-m 4`: `Operation timed out after N milliseconds with 0 bytes received`, `closing connection #0`.
  A silent server with no interim reply writes the same two lines.
- `--anyauth -u a:b` on a `401` with `Content-Length: 4`: `Ignoring the response-body`, `setting size while ignoring`, then the
  blank `< ` line; the ignored body is neither reported as data nor written to stdout.

## Decision

1. `PoolingConnector` does not ask an idle connection with an `rtsp` or `rtsps` key whether its peer closed it; the
   check stays for every other scheme. The RTSP handler then reuses it and the request fails as curl's does.
2. The RTSP handler writes `Server auth using <scheme> with user '<user>'` before every request that sends an
   `Authorization` value, and before the first request when `--digest` is the one scheme allowed and there is a user.
3. The RTSP reply reader reports a 101's trailing bytes as received data before failing 52, and a status line refused
   after an interim reply as a head line (and to the header output) after `Invalid status line`.
4. The RTSP handler puts `closing connection #N` on a cancellation, so the engine writes it with the timeout's text.
5. A 401 the request is sent again to answer has its `Ignoring the response-body` lines before the blank line, and its
   body is read without being written or reported.

## Consequences

Whether other connection-oriented protocols (FTP, POP3, IMAP, SMTP) skip curl 8.24.0's check is not measured here; they
keep ADR-1650's behaviour. A `-H Authorization:` header given with `-u` still prints the `Server auth using` line for
RTSP; HTTP suppresses it, and RTSP was not measured.
