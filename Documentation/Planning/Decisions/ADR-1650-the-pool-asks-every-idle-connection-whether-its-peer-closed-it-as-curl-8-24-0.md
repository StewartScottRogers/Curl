# ADR-1650: The pool asks every idle connection whether its peer closed it, as curl 8.24.0

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6828 (re-close of GF-0078, upstream test675)
- Decided by Claude under Stewart's delegation.

## Context

ADR-0467's BL-2203 amendment made the pool ask `IConnection.HasPeerClosed` only of a connection
idle for a second or more, and close a closed one without a word, because curl 8.22.0 behaved so.
Upstream test675 (two URLs with different credentials, the server closing after each `200 OK
swsclose`) then drew an extra zero meter line ended by a line feed on stderr, because the HTTP
handler sent the second request on the closed connection and resent it (`Connection died`), which
the meter draws as a restart (`TransferProgressRecorder.ReportRequestResentOnFreshConnection`).

curl 8.24.0 asks differently. `Curl_cpool_conn_seems_healthy` (`lib/conncache.c`) skips its check
only for a connection in use that was checked less than a second ago; an idle connection is always
asked, and `url_match_conn` (`lib/url.c`) then writes `Connection N seems to be dead, terminating`
and closes it (`shutting down connection #N`).

Measured on Windows with the Schannel-build reference, `curl.exe` 8.24.0 (Git for Windows
`ucrt64`), `Record-CurlExchange.ps1 -Connections 2`, test675's two URLs, the server closing after
each response, 45 ms apart:

- Meter on stderr, 6 runs: 5 had no restarted line; the first (cold) run did, because curl wrote
  to the connection before the server's FIN arrived and took `Connection died, retrying a fresh
  connect`. So the extra line is a race in the reference, not a rule.
- `-v -s`, 3 runs: 2 `Connection 0 seems to be dead, terminating` + `shutting down connection
  #0`, a fresh connect, no `Reusing`; 1 `Reusing existing http: connection` + `Recv failure` +
  `Connection died, retrying a fresh connect`.
- Curl, 6 runs: the extra line every time, on a machine where the FIN had always arrived.

## Decision

1. `PoolingConnector` asks every idle connection with the key whether its peer closed it
   (`HasPeerClosed`), however short a time it sat idle, and reports a closed one with
   `Connection N seems to be dead, terminating` and `shutting down connection #N` before it opens
   a new connection. `LivenessCheckIdleTime` goes.
2. The text gains `, terminating`, as 8.24.0's `url.c` writes it (measured in the reference's `-v`).
3. The HTTP handler's `Connection died` resend (ADR-0489) stays for the race the reference also
   loses: a FIN that arrives after the check.

## Consequences

A closed idle connection never gets a request written to it, so the meter has no restarted line
in the usual case, matching 5 of the reference's 6 runs; test675's stderr is then the reference's
common answer rather than its race. ADR-0467's amendment (decision 3 as amended) no longer holds
for curl 8.24.0 and is replaced by this one.
