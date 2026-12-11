---
id: BL-6729
title: curl-mcp: --npipe (and the unix-socket options) are not file paths; decide and apply how CURL_MCP_ROOT treats them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Mcp/Curl.Mcp.UnitLibrary, Hosts/Mcp/Curl.Mcp.UnitTests, Hosts/Mcp/Curl.Mcp/CurlMcpHost.cs, Hosts/Mcp/Curl.Mcp/Tools/CurlCommandMcpTool.cs, Hosts/Mcp/Curl.Mcp/README.md, Documentation/Planning/Decisions/ADR-1626-curl-mcp-confines-pipes-and-sockets-to-an-allow-list.md]
requirement: none
created: 2026-12-11
completed:
---
# BL-6729 — curl-mcp: --npipe (and the unix-socket options) are not file paths; decide and apply how CURL_MCP_ROOT treats them

## Goal

An agent can use `--npipe` through curl-mcp's `curl` tool under a recorded, deliberate rule (not a file-path check that can never pass), and a `CURL_MCP_ROOT` that is not a usable directory gives a clear refusal instead of a host error.

## Context

Reported by the Surly book (Surly commit 63f89845); it blocks book task 0471. curl-mcp's path policy checks `--npipe`'s value as a file path under `CURL_MCP_ROOT`, so every pipe name is refused. `--unix-socket` and `--abstract-unix-socket` likely have the same problem.

This is a security decision, not only a bug: `CURL_MCP_ROOT` confines what an agent can touch, and a local pipe or socket can reach privileged local services (for example the Docker engine's pipe or socket). Decide in an ADR (decided by Claude under Stewart's delegation) how the MCP host treats pipe and socket endpoints - for example a separate allow-list environment variable naming the pipes and sockets an agent may use, refused by default with a message naming that variable - and apply the same rule to `--npipe`, `--unix-socket` and `--abstract-unix-socket`. Find the policy code under `Hosts/Mcp` (search for `PathRefused` and `CURL_MCP_ROOT`) and widen `touches` when claiming.

The report, verbatim:

> # Curl bug report, 2026-12-11 09:20
> 
> Found while writing the book's batch-18 agent recipes (ADR-0023). Build: curl-mcp from nuget.org, Surly.Curl.Mcp 0.4.0-preview.17 (Curl 3e981616e1), win-x64. Re-run on 2026-12-11 before this report was written. Not filed before; the earlier reports of this batch are 2026-12-10T2315 (BL-6716 to BL-6718) and 2026-12-11T0530 (BL-6724).
> 
> | # | Area | Finding | Severity |
> |---|---|---|---|
> | 1 | curl-mcp, `curl` tool | `--npipe` is refused as `PathRefused`, "outside CURL_MCP_ROOT": the pipe name is checked as a file path, so no named pipe can ever be used through curl-mcp | Normal: `--npipe` cannot be used by an agent |
> 
> ## 1. curl-mcp checks `--npipe`'s value as a file path
> 
> A named pipe (`\\.\pipe\<name>`) is not a file and never lies inside `CURL_MCP_ROOT`, so the root check refuses every `--npipe` value before curl runs. Setting `CURL_MCP_ROOT=\\.\pipe\` instead makes the host fail with "An error occurred invoking 'curl'.". The `transfer` tool has no field for a pipe.
> 
> Repro, with the pinned curl as the MCP client (any MCP client does the same):
> 
> ```
> export CURL_MCP_ROOT="$PWD"
> curl -s "mcp+stdio://localhost/<path to Curl.Mcp.exe>" \
>   -d '{"name":"curl","arguments":{"args":["-sS","--npipe","\\\\.\\pipe\\surly-probe","http://localhost/hello.txt"]}}'
> curl -sS --npipe '\\.\pipe\surly-probe' http://localhost/hello.txt; echo "exit $?"
> ```
> 
> Observed:
> 
> ```
> {"exitCode":null, ..., "failure":{"kind":"PathRefused","text":"Refused --npipe: --npipe '\\\\.\\pipe\\surly-probe' resolves to '\\\\.\\pipe\\surly-probe', which is outside CURL_MCP_ROOT (...)."}, "isError":true, ...}
> curl: (7) Failed to connect to the named pipe \\.\pipe\surly-probe: The named pipe was not found
> exit 7
> ```
> 
> Expected: the `curl` tool passes `--npipe` to curl as the command line does (exit 7 here, since no pipe is listening, and a transfer when one is). `--npipe` names a pipe, not a file to read or write, so it should not go through the CURL_MCP_ROOT path check; `--unix-socket` and `--abstract-unix-socket` may need the same look.
> 
> Book task that waits on this: `npipe-fetch-over-a-named-pipe-from-an-agent` (task 0471), parked until a curl-mcp release has it.
> 

## Acceptance criteria

- [ ] An ADR records how curl-mcp treats pipe and socket endpoints and why (security trade-off stated).
- [ ] `--npipe`, `--unix-socket` and `--abstract-unix-socket` are no longer checked as file paths under `CURL_MCP_ROOT`; each follows the ADR's rule, with unit tests for allowed and refused values and the refusal message.
- [ ] Setting `CURL_MCP_ROOT` to a value that is not a usable directory (such as `\\.\pipe\`) gives a clear tool refusal naming the variable, not "An error occurred invoking 'curl'.", tested.
- [ ] Curl.Mcp's README and the tool's description document the rule; `--ai-help` is unchanged.
- [ ] Curl.Mcp and Curl.Mcp.UnitLibrary stay at 100% line and branch coverage, complexity <= 10.
- [ ] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told the tag, commit and the rule.

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 358fbb62 56dd28d6 99a5087e e4deb5cf 4d86bd57 81ced88d.
