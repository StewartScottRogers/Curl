---
id: BL-7737
title: Requests that extension hooks make for ws, wss and http transfers go over --npipe and --vm-socket, not beside them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions, Extended/Features/WebSocketExtendedConnect, Extended/Features/WebSocketRepl, Hosts/Curl/Curl.Console/CurlComposition.cs, Hosts/Curl/Curl.Console.UnitTests/ExtensionConnectionHookTests.cs, Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs, Transfer/Engine]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7737 — Requests that extension hooks make for ws, wss and http transfers go over --npipe and --vm-socket, not beside them

## Goal

`--ws-extended-connect h2` with `--npipe` or `--vm-socket` opens the pipe or socket, or is refused with nothing sent over IP.

## Context

Found while fixing BL-7731. Measured with the built curl: `--npipe \\.\pipe\nosuch --ws-extended-connect h2 ws://127.0.0.1:P/a` connects to port P over TCP. Read from the code: transfer hooks get curl's own connector when the connection hook reaches one endpoint only (`ConnectionHooks.ExtensionRequestConnectorOver`, ADR-1815), which suits requests to another host but not a hook that carries the transfer itself. Other transfer hooks that open the transfer's own connection may do the same (not checked).

## Acceptance criteria

- [x] The measured command sends nothing to port P.
- [x] Requests to another host (token endpoint, collector) still keep curl's connector.
- [x] Focused unit tests pin both.

## Notes

- Commit 76808fe9d3.

- Cause: ADR-1815 lends hooks curl's own connector past a one-endpoint hook, and the `--ws-extended-connect` and `--ws-repl` hooks, which carry the transfer, used that connector. Fixed with `TransferHookServices.TransferConnector` (ADR-2064).
- Measured with the built curl: `-v --npipe \\.\pipe\nosuch --ws-extended-connect h2 ws://127.0.0.1:1/a` ends `curl: (7) Failed to connect to the named pipe \\.\pipe\nosuch: The named pipe was not found`, with no TCP connect line.
- `--ws-repl` had the same fault and is fixed too. No other transfer hook opens the transfer's own connection through `Connector` (read from the code).

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: 0740d9dd 77059865 4dcb4cdd.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
