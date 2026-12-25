# ADR-1947: No speed is checked before the handler reports the transfer started

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7220)

## Context

Measured 2026-12-24 on Windows, curl 8.24.0, `-Y 100 -y 2`, loopback servers that answer late or never and close after 9 s:

| Server | curl |
| --- | --- |
| SOCKS4a or SOCKS5 proxy silent | 97 after 9 s |
| HTTP proxy silent to `CONNECT` | 56 after 9 s |
| TLS handshake silent: target, target through a tunnel, or HTTPS proxy | 35 after 9 s |
| FTP server silent before or after its greeting | 56 after 9 s |
| Tunnel opened after 5 s, then silent | 28 at 7.0 s |
| HTTP or DICT server silent after the connect | 28 at 2.0 s |

WSL Ubuntu curl 8.24.0 likewise ran past a silent SOCKS or `CONNECT` proxy under the same options. Curl's watchdog measured
from the attempt's start, so it ended each handshake with exit 28.

## Decision

For a URL whose handler reports the transfer started (`dict`, `ftp(s)`, `gopher(s)`, `http(s)`, `imap(s)`, `ldap(s)`, `pop3(s)`,
`rtsp`, `scp`, `sftp`, `smtp(s)`, `ws(s)`, and a URL with no scheme) the engine pauses the watchdog before the attempt
(`TransferPerformer.HoldSpeedCheckUntilTransferStarts`), and `ITransferProgress.ReportTransferStarted` resumes it, the slow spell
starting then. Every other URL is checked from the attempt's start, as before.

## Consequences

- `--connect-timeout` and `-m` alone bound a connect or a handshake, as in curl.
- A later hop of `-L` is checked while it connects, as before; not measured.

## Alternatives considered

- **Tell the watchdog from the connector's tunnel code.** It needs a new member of `ITransferEvents` that every wrapper forwards, and would
  still check a direct TLS handshake and an FTP login. Rejected.
- **Pause for every URL.** A handler that reports no start, `tftp` or an extension, would never be checked. Rejected.