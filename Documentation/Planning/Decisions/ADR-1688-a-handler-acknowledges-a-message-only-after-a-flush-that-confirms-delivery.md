# ADR-1688: A handler acknowledges a message only after a flush that confirms delivery

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation

## Context

A `stomp` subscribe sends `ACK` once a message body is written (BL-6899), and fitness finding EXT-218 showed
that "written" was not enough. Standard output hides a failed write or flush until curl's 4096-byte stdio buffer
would be full (`StandardOutputFailureDeferringStream`), and an `-o` file ignores the flush after each write,
reporting it at close. Both match curl for curl's own protocols and must stay. A handler that tells a server to
drop a message cannot use them as they are: with short messages it acknowledged bytes that were lost.

## Decision

- `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, token)` in `Curl.Protocol.Abstractions` is a
  flush that must fail when any byte written to the output was lost. A handler that acknowledges messages calls
  it after writing each body and acknowledges only when it returns; an `IOException` ends the transfer with
  exit 23 and the message unacknowledged.
- The request is an `AsyncLocal` flag set for the length of that flush, read by the two streams that hide
  failures: `StandardOutputFailureDeferringStream` and `DeferredOutputFileStream`. Every other stream around the
  output only has to forward `FlushAsync`, as they do already. Nothing changes for any other flush.

## Alternatives

- A member on `ITransferContext`: every context that wraps another (about a dozen, in the extensions) would
  have to forward it, and one that forgot would acknowledge lost messages without a compile error.
- An interface on the output stream: handlers receive the output through several wrappers, each of which would
  have to implement it, with the same silent failure.
- Making every flush throw: changes what curl's own protocols report under `-N` and at a transfer's end.

## Consequences

`stomp` and `stomps` use it; `amqp` and `amqp1` are to use it in BL-7028. A stream that buffers or hides
failures and is put around a transfer's output must answer a confirming flush. Bytes a pipe accepted before its
reader exited count as delivered: no writer can know more.
