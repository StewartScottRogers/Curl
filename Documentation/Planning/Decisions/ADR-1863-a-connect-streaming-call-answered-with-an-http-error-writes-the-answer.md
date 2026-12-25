# ADR-1863: A Connect streaming call answered with an HTTP error writes the answer

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7198
- Decided by Claude under Stewart's delegation (BL-7198, EXT-300)
- Amends [ADR-1139](ADR-1139-connect-rpc-sends-connect-unary-and-streaming-calls-with-json.md)

## Context

`--connect-rpc stream` read every answer as enveloped messages. A 404 with the body `{"code":"not_found"}` ended with
exit 8, `Connect: the response ends inside an enveloped message`, and showed neither the status nor the body.

## Decision

A streaming response in the Connect protocol always has the status 200 ("Streaming-Response"). An answer with any other
status is therefore not a Connect stream: it is written unchanged and keeps curl's own result, as `--connect-rpc unary`
and `--grpc-web` (ADR-1132) do. The exit code is 0, or 22 with `-f`, and `-w '%{http_code}'` gives the status.

A 200 whose body is not enveloped messages still ends with exit 8, as ADR-1139 decided.

## Consequences

A script that took exit 8 for a refused streaming call now needs `-f` or `%{http_code}`, as for any HTTP transfer.
