# ADR-1633: An extension reads the transfer's standard input through `TransferHookServices.StandardInput`

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6735 (the Surly book's report of 2026-12-11T1800)
- Decided by Claude under Stewart's delegation.
- Builds on ADR-1039 (`TransferHookServices`) and ADR-1081 (`--ws-repl`).

## Context

`--ws-repl` read lines from a static `Console.OpenStandardInput()`. In the console that is the same stream `-d @-` reads, but
in curl-mcp it is the MCP transport, which never ends and carries JSON-RPC, so the REPL upgraded, sent nothing and ended at
`-m` with exit 28 while the console with the same input echoed and exited 0. The `curl` tool already gives curl its own
`stdin` as the run's standard input stream, which `-d @-`, `-T -`, `-K -`, `-F @-` and a telnet transfer read.

## Decision

- `TransferHookServices` gains `StandardInput` (`Stream`, init-only, default `Stream.Null`): the transfer's standard input,
  the stream the run's `CurlCommandRunner` was given. `ForHandler` copies it when it adds the DPoP key source or the
  refusal flag.
- `Curl.Console`'s composition passes the run's `standardInput` to every path that builds the hooks' services: the
  executable's runner, the runner over given connectors (tests) and the dialing runner (curl-mcp and the conformance
  harness). `ExtensionTransferHooksOf` and `ExtensionHandlerHooksOf` take it as a trailing optional `Stream?`, `null` meaning
  `Stream.Null`.
- `--ws-repl` reads `services.StandardInput` per transfer, decoded as UTF-8 as before (a text frame carries UTF-8, RFC 6455
  section 5.6). One stream has one pending line, so `WebSocketReplExtension.LinesOver(Stream)` keeps one
  `WebSocketReplLineReader` per stream in a `ConditionalWeakTable`: every `--next` group of one run shares it, as the
  process's one standard input was shared before, and a run in curl-mcp gets its own because each tool call has its own
  stream.
- `Curl.Api` gives its hooks no standard input (`Stream.Null`): a `CurlRequest` has no stdin, and reading the host process's
  would be the same defect. A `--ws-repl` request through the API therefore ends its session at once.
  Amended by ADR-1636 (BL-6738): `CurlRequest.StandardInput` gives a request's hooks their input, and `Stream.Null` is the default only.
- `InProcessCurlCommandRunner` takes its `ITcpDialer` as a constructor argument (the parameterless one gives the
  production `TcpDialer`), so a Curl.Mcp unit test runs the tool's `--ws-repl` over an in-memory echo server.

## Alternatives rejected

- A member on `ITransferContext`: it has ten forwarding wrappers in extensions, each would have to forward it or silently
  give an empty stream, and `Curl.Protocol.Abstractions` is every protocol's contract. The services are passed beside the
  context through every wrapper unchanged.
- A static the host sets: a static service locator, and curl-mcp runs tool calls one after another in one process.

## Sweep

No other extension under `Extended/` reads `Console` input or writes `Console.Out` at run time. `CodeGeneration`'s
`Console.OpenStandardOutput` is text inside the C# source it generates for the user, not a call it makes.
