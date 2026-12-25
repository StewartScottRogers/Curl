# ADR-1936: an MCP stdio server's standard error is piped only when --stderr redirects it (BL-7351)

- Status: Accepted
- Date: 2026-12-24
- Decided by Claude under Stewart's delegation.

## Context

An `mcp+stdio://` server's standard error is its log. Curl started the server with that stream inherited, so under
`--stderr` the log still went to the process's standard error. `mcp+stdio://` is an extension, so there is no curl
behaviour to match; `--stderr` should hold everything the run writes to standard error.

## Decision

- While `--stderr` redirects standard error, the server is started with its standard error piped, and Curl copies the
  bytes as they arrive to the `--stderr` file, or to standard output for `--stderr -`.
- Without `--stderr` the server still inherits the process's standard error, so it keeps a terminal, its colours and
  its ordering, and nothing changes for those runs.
- A host's process starter pipes it through `IExtensionProcessStarter.StartWithStandardErrorPiped`, which by default
  starts the program as `Start` does.
- Ending the session waits at most one second for the rest of the piped bytes once the server has exited or been killed,
  so a program the server left running, holding the pipe open, does not hold the run.
- A failed write ends the copy and leaves the transfer as it was.

## Not covered

A `curl-proto-<scheme>` helper still inherits the process's standard error; that is a task of its own.
