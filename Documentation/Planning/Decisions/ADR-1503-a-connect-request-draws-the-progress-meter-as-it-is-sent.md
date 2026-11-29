# ADR-1503: A proxy CONNECT request draws the progress meter as it is sent

- Status: Accepted
- Date: 2026-11-29
- Decided by Claude under Stewart's delegation (BL-6139)
- Follows: [ADR-1497](ADR-1497-the-meter-of-a-transfer-that-fails-in-a-connect-tunnel-gets-no-newline.md)

## Context

curl calls its progress callback while it waits for a proxy's CONNECT reply. Curl drew the meter
only once the transfer had started, or after a failure that carried a CONNECT status.

Measured on Windows against curl 8.22.0 and `-p -x <proxy>` with `Record-CurlExchange.ps1 -Script`:

- The meter's header and zero row follow the CONNECT request, before the reply's `-v` lines, then
  one row a second while the reply is awaited. `-m 1` leaves the zero row alone and `-m 3` the rows
  up to `00:02`, then `curl: (28) ...` with no newline between.
- Under `-#` the request draws nothing. A reply 100 ms or more later draws the spinner frame
  `\r#=#=#` padded to the width, and each second of waiting one more frame. A newline follows the
  `curl: (N)` line even when no frame was drawn.

## Decision

- `Curl.Console` wraps a transfer's events in `ProxyConnectProgressTransferEvents`, only when the
  runner writes progress. A request head starting `CONNECT ` calls
  `TransferProgressRecorder.ReportProxyConnectSent`; each response header line before the transfer
  started calls `ReportTimePassed`. The connector needs no new report: it already passes the request
  and the reply to the transfer's events.
- From that report the recorder writes the meter live and drives the bar. The once-a-second ticks
  are re-armed 100 ms late, so a `-m` of whole seconds ends the transfer before that second's draw.
- A failure before the transfer started, after a CONNECT was sent, ends the meter with no newline,
  whether or not the proxy answered.
- The same holds on every platform.

## Consequences

`CurlCommandRunnerTunnelMeterTimingTests` and `TransferProgressRecorderProxyConnectTests` pin it.
The `-#` bar is still written after the transfer ([ADR-0082](ADR-0082-the-progress-bar-replays-curls-callback-from-the-handlers-reports.md)),
so under `-v -#` its frames follow the tunnel's `-v` lines, where curl writes them among those lines.
