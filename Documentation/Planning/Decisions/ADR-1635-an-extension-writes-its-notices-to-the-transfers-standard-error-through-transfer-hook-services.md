# ADR-1635: An extension writes its notices to the transfer's standard error through `TransferHookServices.StandardError`

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6737 (the Surly book's report of 2026-12-11T2110)
- Decided by Claude under Stewart's delegation.
- Builds on ADR-1633 (`TransferHookServices.StandardInput`, its input-side twin) and ADR-1045 (`--oauth2-device`).

## Context

`--oauth2-device`'s "To sign in, open ... and enter the code ..." line and GraphQL's error lines were written to
`Console.Error`, bound when the hook was activated. In the console that is the run's standard error. In curl-mcp it is the
MCP host process's own standard error, so the `curl` tool's `standardError` never showed the sign-in line and an agent had no
way to learn the code it had to enter, while the same command line on the console printed it.

## Decision

- `TransferHookServices` gains `StandardError` (`TextWriter`, init-only, default `TextWriter.Null`): where a hook writes what it
  tells the user, the run's standard error. `ForHandler` copies it with `StandardInput`.
- `Curl.Console`'s composition builds one writer per runner over the run's `standardError` stream (UTF-8 without a byte order
  mark, `AutoFlush`, the stream left open) and lends it on every path that builds the hooks' services: the executable's runner,
  the runner over given connectors (tests) and the dialing runner (curl-mcp and the conformance harness).
  `ExtensionTransferHooksOf` and `ExtensionHandlerHooksOf` take it as a trailing optional `TextWriter?`, `null` meaning
  `TextWriter.Null`. In curl-mcp the stream is the one the tool reports as `standardError`.
- `OAuth2TransferHook` passes `services.StandardError` to the flows; it no longer takes a writer, and `OAuth2Options.ActivatedBy`
  no longer binds `Console.Error`. `GraphQlTransferHook` lists the response's errors on `services.StandardError` in its services
  overload; its overload without services (a host that gave none) lists them nowhere.
- `Curl.Api` gives its hooks no standard error (`TextWriter.Null`): a `CurlResponse` has none, and writing the host process's
  would be the same defect. A `--oauth2-device` request through the API therefore shows no sign-in line, as `--ws-repl` has no input there (ADR-1633).
  Amended by ADR-1636 (BL-6738): `CurlRequest.StandardError` gives a request's hooks their writer, and `TextWriter.Null` is the default only.

## Alternatives rejected

- A member on `ITransferContext`: the ten forwarding wrappers in extensions would each have to forward it (ADR-1633 rejected it for input).
- Handing the activators a writer: activation happens per option group before any run's streams exist in the activator signature,
  and the writer must be the run's, so it travels with the services, one per transfer.

## Sweep

No extension under `Extended/` references `Console.Error`, `Console.Out` or `Console.Write*` at run time any more.
`CodeGeneration`'s `Console.OpenStandardOutput` is text inside the C# source it generates for the user, not a call it makes.
