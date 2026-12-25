# ADR-1765: A scheme that delivers only whole results refuses -r and -C and holds to --max-filesize

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7029 (fitness finding EXT-246)

Decided by Claude under Stewart's delegation.

## Context

`redis`, `amqp`, `amqp1`, `stomp`, `kafka`, `coap`, `dns`, `nats`, a `curl-proto` helper, `grpc`, `mcp` and
`signalr` ignored `-r`, `-C` or `--max-filesize` and exited 0: `-C - -o f` appended the whole result to the
partial file. Each delivers a message or a reply, which has no byte range to ask the server for.

## Decision

One shared piece, `WholeResultTransfer` in `Curl.Protocol.Abstractions`, which each of those handlers runs its
transfer through:

- `-r`, and `-C` with an offset other than 0, are exit 4 before anything is sent, as `az`, `oci` and the other
  cloud schemes answer them (ADR-1348). They are not honoured by cutting the whole result on the client: that
  would consume a message to give back part of it.
- `--max-filesize` is exit 63, `Maximum file size exceeded`. The write that would take the output past the limit
  is not made, so a result of one write leaves nothing behind. A handler that acknowledges messages sees a failed
  write and does not acknowledge that one. Earlier messages of a subscription stay written.
- `mqtt5`, `socketio`, `webtransport` and `xmpp`, left out above, run through it too since BL-7248.
- `smb` keeps its own handling, which honours all three.

## Consequences

A script that passed `-C -` to one of these schemes now gets exit 4 and its file is left as it was.
