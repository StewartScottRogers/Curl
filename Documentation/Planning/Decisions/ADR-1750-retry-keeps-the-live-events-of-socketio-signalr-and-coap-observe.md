# ADR-1750: `--retry` keeps the live events of `socketio`, `signalr` and CoAP observe

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7089

Decided by Claude under Stewart's delegation.

## Context

ADR-1692 lets a handler declare output bytes that cannot be fetched again. `socketio`, `signalr` and CoAP observe
stream live events too and declared nothing, so `--retry` emptied them from an `-o` file.

## Decision

The rule of ADR-1692 applies, with `UnrepeatableOutput.FlushDeclaringUnrepeatableAsync` after each write:

| Scheme | Declares | Why |
| --- | --- | --- |
| `socketio`, `socketios` | every event received | The server does not send an event again. |
| `signalr`, `signalrs` | each call the hub makes and each stream item; not a call's Completion result | A live stream or hub call has passed. Repeating the call asks for its result again. |
| `coap`, `coaps` with `--coap-observe` | every notification | A new registration is answered with the current state only. |

An emit's echo and a stream that restarts from its beginning can then appear twice in the file: a duplicate is
visible, a dropped event is not.
