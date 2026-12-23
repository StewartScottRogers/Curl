# ADR-1692: `--retry` keeps the output bytes a handler declares it cannot fetch again

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation

## Context

`--retry` empties an `-o` file before it repeats a transfer, as curl does, because the repeat fetches the data
again. A subscription's repeat does not: the broker has dropped the acknowledged messages, so fitness finding
EXT-235 lost every `stomp` and `mqtt5` message when `-m` ended a subscription run with `--retry`.

## Decision

- A handler declares unrepeatable bytes with `UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, token)`
  in `Curl.Protocol.Abstractions`, after writing them and before acknowledging them.
- The retry then keeps the attempt's bytes in the `-o` file and the next attempt writes after them. The retry
  still happens, and `-v` notes `Keeping N bytes`. No resume offset changes. Standard output already keeps every
  attempt's bytes.
- An attempt that declares nothing is cut back as before, to the end of the bytes kept so far. curl's own
  protocols declare nothing, so their behaviour does not change.

Who declares:

| Schemes | Declares | Why |
| --- | --- | --- |
| `stomp`, `stomps` | every subscribed message | The `ACK` removes it, and a topic never stored it. |
| `mqtt5` and its TLS and WebSocket forms | each message without the retain flag | A new subscription is not sent it again. A retained message is sent again, so keeping it would double it. |
| `amqp`, `amqps` (0-9-1) | the message `basic.get` took | `basic.ack` removes it from the queue. |
| `amqp1`, `amqp1s` | the message received | The `accepted` disposition removes it from its node. |
| `nats`, `natss` | subscribed messages; not a request's reply | Core NATS keeps no message. A repeated request is answered again. |
| `kafka`, `kafkas` | nothing | A fetch reads from an offset and commits nothing, so the repeat reads the same records. |
| `redis`, `rediss` | nothing | One command gets one reply and the transfer ends with it; `SUBSCRIBE` writes only the confirmation, not messages. |

## Alternatives

- A list of schemes in the retry code: the runner would have to know each extension's protocol.
- A `TransferResult` property: a `-m` timeout replaces the handler's result, which is how the finding's
  subscription ends.
- A member on `ITransferContext` or an interface on the stream: rejected for the reasons in ADR-1688.
- No retry once a message arrived: it takes `--retry` away from a subscription whose broker dropped.

## Consequences

A kept file can hold a retained `mqtt5` message twice when the same attempt also received a message without the
retain flag. `--remove-on-error` still deletes the file when the last attempt fails, as the user asked.
Other extensions that stream live events (`socketio`, `signalr`, CoAP observe) declare nothing yet.
