# ADR-2073: curl-mcp limits every tool call and takes its tools off line on the switch or after three failures

- Status: Accepted
- Date: 2027-01-02
- Decided by Claude under Stewart's delegation
- Task: BL-7719

## Context

Stewart approved the compatibility standard for our tools on 2027-01-01 (`Standards/Compatibility.md` in the
ohreallymedia repository): a tool may go off line and must never take its host down. Point 3 asks for a time limit on
every call, a tool that turns itself off after three failures, and one switch that turns off all our tools.

## Decision

- Every `tools/call` has a time limit: 300 seconds, or `CURL_MCP_CALL_TIMEOUT_SECONDS` (1 to 86400). A call that runs
  past it is cancelled, abandoned and answered with a tool error. The `curl` tool's run takes no cancellation, so it may
  go on in the background until it ends; the error says so. The server does not end the process to stop it.
- A failure is a tool call that throws or runs past the limit. A curl exit code or invalid arguments are not failures.
- After three failures in total, every `tools/call` answers a tool error saying why, that the client works as normal, and
  how to reset, update or remove the server. The count is kept in `curl-mcp-failures` beside the switch, with a file
  version, the server version and the client's `clientInfo`. Deleting the file resets it; a different server or client
  version starts a new count. Restarting does not.
- The switch is `%LOCALAPPDATA%\darkfactory\tools-off`, or without `LOCALAPPDATA` `~/.local/share/darkfactory/tools-off`.
  It is looked for on each call, so it acts without a restart.
- Off line, the server still starts and answers `initialize`, `tools/list` and the read-only resources, so the client
  sees a healthy server that explains itself.

## Consequences

A transfer longer than five minutes needs `CURL_MCP_CALL_TIMEOUT_SECONDS`, and three of them take the tools off line
until the file is deleted. Not done here: a separate small launcher in front of the server (point 1) and tests against
the supported host releases (point 6).
