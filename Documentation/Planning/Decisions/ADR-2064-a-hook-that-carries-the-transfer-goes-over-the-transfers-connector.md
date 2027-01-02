# ADR-2064: A hook that carries the transfer goes over the transfer's connector

- Status: Accepted
- Date: 2027-01-02
- Decision: Decided by Claude under Stewart's delegation (BL-7737)
- Amends: [ADR-1815](ADR-1815-an-extensions-own-requests-and-ftp-data-go-through-the-transfers-tunnel.md)

## Context

ADR-1815 lends hooks curl's own connector past a connection hook that reaches one endpoint only (`--npipe`, `--vm-socket`),
because a token endpoint is not behind the pipe. `--ws-extended-connect` and `--ws-repl` are hooks too, but what they open
is the transfer itself. Measured: `--npipe \\.\pipe\nosuch --ws-extended-connect h2 ws://127.0.0.1:P/a` connected to port P.

## Decision

`TransferHookServices` lends two connectors. `Connector` is for requests to other hosts, as ADR-1815 decided.
`TransferConnector` is for the transfer itself: the connection hook's connector, whatever it reaches, inside the certificate
checks. `--ws-extended-connect` and `--ws-repl` use `TransferConnector`, in `Curl.Console` and in the managed engine.

## Consequences

- The WebSocket goes over the pipe or socket. `h3` is refused with exit 7, `QUIC is not available on this connector`, and
  nothing is sent.
- A hook that carries a transfer in curl's place must use `TransferConnector`.
