# ADR-1852: --http3 starts TCP half the head start after the ClientHello when the server is silent

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7280)
- Amends: [ADR-0144](ADR-0144-http-3-is-hand-built-over-a-hand-built-quic-and-http3-races-tcp-as-curls-ngtcp2-build-does.md) section 4,
  [ADR-1326](ADR-1326-the-first-quic-attempt-of-a-process-leads-tcp-by-a-cold-start-allowance.md),
  [ADR-1781](ADR-1781-over-quic-a-cacert-chain-is-judged-without-a-revocation-check-and-a-refusal-ends-with-failed-to-connect.md)

## Context

Against a UDP port that never answers, `--http3` waited 1.2 s before it tried TCP: the happy-eyeballs timeout of 200 ms and ADR-1326's
allowance of 1 s for the first QUIC attempt of a process, which in the command-line tool is every first URL. With `--connect-timeout 1` QUIC
used the whole limit up, and TCP then got a second one, so the command took 2 s.

curl 8.24.0 `--http3 -sSv -k`, measured on 2026-12-23 on Windows (LibreSSL) and Linux (OpenSSL 4.1.1):

| Server | curl |
|---|---|
| UDP silent | TCP starts at 100 ms: `h3 has not seen any data after 100ms, starting h2`; at 200 ms with `--happy-eyeballs-timeout-ms 400` |
| UDP answers with junk (Windows only) | TCP starts at 200 ms: `h3 inconclusive after 200, starting h2` |
| UDP and TCP silent, `--connect-timeout 1` | both end at 1005 ms, exit 28; the error is the QUIC attempt's |
| UDP silent, TCP closed | exit 28 with the TCP attempt's `Failed to connect to` line |
| UDP silent, TCP reset after 12 s, no limit (Windows only) | exit 55 with the QUIC attempt's `Failed to connect to` line |
| UDP silent, `--connect-timeout 1 --happy-eyeballs-timeout-ms 5000` (Windows only) | TCP is not tried: `Connection time-out`, then the QUIC attempt's error |

## Decision

- The connector reports on the target's `QuicConnectProgress` when the ClientHello has gone out and when any datagram has come back. TCP
  starts half the happy-eyeballs timeout after the ClientHello when nothing came back, and after the whole head start otherwise.
- ADR-1326's allowance stays for a server that has answered. The time spent compiling before the ClientHello goes out does not count
  against QUIC, and against a silent server the allowance no longer delays TCP.
- An attempt that reports no ClientHello, such as one waiting for another transfer's connection, leads by the whole head start.
- Both attempts share one `--connect-timeout`, counted from the race's start. An attempt that uses it up leaves none for the other.
- When both fail, the exit code is the QUIC attempt's. The message is that of the attempt that failed first while both ran, or TCP's
  when QUIC had failed before TCP started, as ADR-1781 measured.
- A cancelled transfer cancels both attempts, and disposes a connection either still opens.

## Consequences

- With `--http3` a host that drops UDP costs about 0.1 s more than TCP alone, as with curl, where it cost 1.2 s.
- A server more than 100 ms away sees a TCP connection beside the QUIC one more often, as curl's does.
- A race an `--alt-svc` entry starts with TCP still waits the whole 200 ms for QUIC; curl 8.24.0 applies the same 100 ms there (BL-7297).