---
id: BL-6729
title: curl-mcp: --npipe (and the unix-socket options) are not file paths; decide and apply how CURL_MCP_ROOT treats them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Mcp/Curl.Mcp.UnitLibrary, Hosts/Mcp/Curl.Mcp.UnitTests, Hosts/Mcp/Curl.Mcp/CurlMcpHost.cs, Hosts/Mcp/Curl.Mcp/Tools/CurlCommandMcpTool.cs, Hosts/Mcp/Curl.Mcp/README.md, Hosts/Mcp/Curl.Mcp/.mcp/server.json, Hosts/Mcp/Curl.Mcp.Protocol.UnitTests/Tools/GoldenToolsResponses.cs, Hosts/Mcp/Curl.Mcp.IntegrationTests/Golden, Documentation/Planning/Decisions/ADR-1627-curl-mcp-confines-pipes-and-sockets-to-an-allow-list.md]
requirement: none
created: 2026-12-11
completed: 2026-12-11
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

- [x] An ADR records how curl-mcp treats pipe and socket endpoints and why (security trade-off stated).
- [x] `--npipe`, `--unix-socket` and `--abstract-unix-socket` are no longer checked as file paths under `CURL_MCP_ROOT`; each follows the ADR's rule, with unit tests for allowed and refused values and the refusal message.
- [x] Setting `CURL_MCP_ROOT` to a value that is not a usable directory (such as `\\.\pipe\`) gives a clear tool refusal naming the variable, not "An error occurred invoking 'curl'.", tested.
- [x] Curl.Mcp's README and the tool's description document the rule; `--ai-help` is unchanged.
- [x] Curl.Mcp and Curl.Mcp.UnitLibrary stay at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told the tag, commit and the rule.

## Notes

- Rule (ADR-1627, decided by Claude under Stewart's delegation): `--npipe`, `--unix-socket` and `--abstract-unix-socket` values are local endpoints, never file paths; `CURL_MCP_ROOT` does not judge them. They are allowed only when the new `CURL_MCP_SOCKETS` lists them (`PATH`-separated; exact ordinal match, or an entry ending in `*` matches a prefix). Unset, every pipe and socket is refused with a `PathRefused` error naming the option, the value and `CURL_MCP_SOCKETS`. A `--unix-socket` inside the root is now refused until listed (stricter than before; stated in the ADR). Socket proxy URLs keep the root check.
- Bad root: `\\.\pipe\` passed `Directory.Exists` and the process's current directory became `\\.\pipe`, so the runner's working-directory guard threw on every call ("An error occurred invoking 'curl'."). `McpConfinementRoot` now refuses a Windows device path (`\\.\`, `\\?\`) as it refuses a relative or missing folder: the server stops at start-up with "CURL_MCP_ROOT names '\\.\pipe\', a device path rather than a folder: set CURL_MCP_ROOT to a folder on a disk, and list pipes and sockets in CURL_MCP_SOCKETS." This is a start-up refusal, not a per-call tool refusal: one rule for every bad root value (ADR-0548), so a server never starts and then fails each call (ADR-1627 section 4).
- Code: `McpLocalEndpointAllowList` (new), `McpValuePath.IsLocalEndpoint`, `McpArgumentChecker.CheckPath`, `McpExtensionOptionPathTable.LocalEndpointOptionNames` (`npipe` moved out of the path set), `McpOptionValuePaths.SocketPaths`, `McpConfinementRoot.ThrowUnlessUsableFolder`/`IsDevicePath`, `CurlMcpHost.CreateRegistry` reads the variable. Tool description (and the three golden copies), `Curl.Mcp` README, `Curl.Mcp.UnitLibrary` README and `.mcp/server.json` document it. `--ai-help` unchanged.
- Tests: Curl.Mcp.UnitTests 714 passed (fast filter); Curl.Mcp.Protocol.UnitTests 170 passed; Curl.Mcp.IntegrationTests golden conversations 30 passed.
- Gates (Measure-CodeQuality -Library Curl.Mcp,Curl.Mcp.UnitLibrary): both 100% line and branch (Curl.Mcp 438/438 lines, 122/122 branches; Curl.Mcp.UnitLibrary 1536/1536, 790/790), 0 failing members, worst CRAP 10. Changed methods' complexity (coverage report): CheckPath 8, McpOptionValuePaths.PathsIn 7, ThrowUnlessUsableFolder 6, NamesNoFile 6, McpArgumentChecker ctor 6, all others 4 or less.
Tagged v0.4.0-preview.19 at master 9ed47f879c on 2026-12-11; release run 48869069901 pushed the 16 packages to nuget.org; the surly session was told the tag, commit and the CURL_MCP_SOCKETS rule.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 358fbb62 56dd28d6 99a5087e e4deb5cf 4d86bd57 81ced88d.
- 2026-12-11: Doing -> Blocked. waiting for the preview tag
- 2026-12-11: Blocked -> Doing. Criteria at claim: 358fbb62 56dd28d6 99a5087e e4deb5cf 4d86bd57 81ced88d.
- 2026-12-11: Doing -> Done. v0.4.0-preview.19 released; surly told
