# ADR-1636: A `CurlRequest` gives its extensions' hooks a standard input and a standard error, and a `--ws-repl` session ends cleanly when the peer has gone

- Status: Accepted
- Date: 2026-12-12
- Task: BL-6738 (the Surly book's report of 2026-12-12T0110, a preview.20 regression)
- Decided by Claude under Stewart's delegation.
- Amends ADR-1633 and ADR-1635, which decided that `Curl.Api` gives its hooks `Stream.Null` and `TextWriter.Null` and has no way to
  change either.

## Context

ADR-1633 moved `--ws-repl` from the process's standard input to `TransferHookServices.StandardInput`, and ADR-1635 moved
`--oauth2-device`'s sign-in line to `TransferHookServices.StandardError`. `Curl.Api` gave both empty values and a `CurlRequest` had
no member to change them, so a C# program that fed the REPL through its own standard input (it worked on preview.19) lost its only
way to, and could no longer see the device sign-in line. A request with no input also ended its session with an exception in the
caller's process.

## Decision

- `CurlRequest.StandardInput` (`Stream?`) and `CurlRequest.StandardError` (`TextWriter?`), both `null` by default. `CurlClient`
  copies them onto the transfer's options as `EasyOptions.ExtensionStandardInput` and `ExtensionStandardError`, and
  `ExtensionHookActivation.HooksFor` builds the hooks' `TransferHookServices` with them, `null` meaning `Stream.Null` and
  `TextWriter.Null`. Only a request that sets extension options reaches the hooks, so the members are read only then.
  The client closes neither stream. `Curl.Console`, curl-mcp and `Libcurl` are unchanged: the console and curl-mcp already lend the
  run's streams, and `Libcurl` activates no extension options.
- `WebSocketReplSession` ends with the outcome of its receive side when the send of the end of input's close fails with an
  `IOException` because the peer had gone. Before, `AwaitStoppedAsync` rethrew that send failure ahead of the receive side's
  own outcome, so a server that ended the connection as the close was sent turned a finished session into an `IOException`
  (exit 56 in the hook, and an exception from the body read in `Curl.Api`) whose text hid the real ending. A receive failure is
  still a failure: it is awaited after the send and throws as before.

## Cause of the crash

The report's unhandled exception could not be reproduced with a clean peer: a loopback server that answers, ignores, or ends the
connection after the close gives a clean end on `Curl.Api` before and after. The one path that threw was the send of the close
failing on a connection the peer had ended, whose `IOException` escaped the session ahead of the receive side's outcome
(`WebSocketReplSessionPeerGoneTests`, failing before this change). That is fixed; the book's own program must still catch
`CurlException`, which any failed transfer throws from `SendAsync` or the body read.

## Alternatives rejected

- Reading the host process's standard input when the request gives none: the defect ADR-1633 removed (curl-mcp's transport).
- A `CurlClientOptions` member: input and notices belong to one transfer, not to every transfer of a client.
