# Curl.Mcp

A complete managed C# reimplementation of curl and libcurl for .NET 10: no native libcurl, native-AOT ready, and it behaves like curl 8.24.0. Run it as an MCP server with `dnx Surly.Curl.Mcp`.

An MCP server that runs curl for AI agents. It serves Curl, the drop-in C# replacement for the
curl command-line tool (<https://github.com/StewartScottRogers/Curl>), over standard input and
output, using the Model Context Protocol (MCP). Any MCP client can use it: GitHub Copilot in VS
Code and Visual Studio, Claude, and others.

It is a thin host. The tool logic lives in [`Curl.Mcp.UnitLibrary`](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Mcp/Curl.Mcp.UnitLibrary/README.md) (base class library only);
this project holds the host wiring and the packing. Design: ADR-0548, ADR-0799, ADR-2073 and
`Documentation/Planning/Curl-Mcp.md`. It sits beside the other hosts, [Curl.Console](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Curl/Curl.Console/README.md) (the `curl` executable, whose `--ai-help` text it serves as MCP resources) and [Curl.Api](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Api/Curl.Api/README.md). Terms are those of the [Glossary](https://github.com/StewartScottRogers/Curl/blob/master/Documentation/Wiki/Glossary.md).

## Run it

```
dnx Surly.Curl.Mcp
```

The server speaks MCP on standard input and output; its log lines go to standard error. Set
`CURL_MCP_ROOT` first (see Environment), or every file access is refused.

## Tools

| Tool | Does |
| --- | --- |
| `curl` | Runs curl in-process with an argument array (`args`, optional `stdin`), exactly as the command line would; returns standard output, standard error and the exit code. A nonzero exit is a tool error. |
| `transfer` | Makes one request described by fields (`url` required; `method`, `headers`, `body`, `followRedirects`, `timeoutSeconds`, `insecure`, `proxy`, `userAgent`, `minTlsVersion` as `1.0` to `1.3`, `caFile` inside `CURL_MCP_ROOT`); returns the status, headers, body (text, or base64 when not UTF-8) and transfer information. `file:` URLs are refused. |
| `parse_url` | Parses a URL with libcurl's URL API; returns the rebuilt URL and its parts (scheme, user, password, options, host, port, path, query, fragment, zoneId). |
| `build_url` | Builds a URL from its parts with libcurl's URL API; returns the whole URL. |
| `version` | Reports what `curl -V` reports: the version, protocols, features and TLS backend. |

## Resources

The `--ai-help` Markdown, so an agent can look up any option:

| Resource | Holds |
| --- | --- |
| `curl://ai-help` | The index of options and categories (`curl --ai-help`). |
| `curl://ai-help/all` | The full reference (`curl --ai-help all`). |
| `curl://ai-help/<category>` | One option category (`curl --ai-help <category>`), one resource per category. |

## Environment

| Variable | Required | Meaning |
| --- | --- | --- |
| `CURL_MCP_ROOT` | yes, to touch any file | Every file curl reads or writes must lie inside this directory. An absolute path of an existing folder on a disk; the server stops at start-up, naming the variable, if it is set to anything else, a Windows device path such as `\\.\pipe\` included. |
| `CURL_MCP_SOCKETS` | no | The named pipes and Unix sockets the `curl` tool may connect through with `--npipe`, `--unix-socket` and `--abstract-unix-socket`, separated as `PATH` is (`;` on Windows, `:` elsewhere). An entry matches a name equal to it, letter for letter; an entry ending in `*` matches every name it starts. Unset, every pipe and socket is refused. See ADR-1627. |
| `CURL_MCP_MAX_RESPONSE_BYTES` | no | The most bytes of output a tool returns; 1048576 when unset. A positive whole number; anything else stops the server at start-up. |
| `CURL_MCP_CALL_TIMEOUT_SECONDS` | no | The most seconds one tool call may take; 300 when unset. A whole number from 1 to 86400; anything else stops the server at start-up. |

## File access is confined

An agent driving curl can read and write files, so every path a tool would use must resolve
inside `CURL_MCP_ROOT`, with `..` and symbolic links resolved. A relative path resolves against
the root, which is also the server's current directory. The `curl` tool checks the paths in
option values and the paths embedded in them (`-d @file`, `-F name=@file`, `-w @file`,
`file://` URLs, `-K` config files) before curl runs; a path outside the root is refused with a
tool error naming the option, and no transfer starts. An option the server cannot classify is
refused. With `CURL_MCP_ROOT` unset every path is refused, though a transfer that touches no
file still runs. Network access is not restricted.

## Pipes and sockets are listed, not confined

A named pipe or Unix socket is not a file, so `CURL_MCP_ROOT` does not judge the value of
`--npipe`, `--unix-socket` or `--abstract-unix-socket`. Such an endpoint can reach a privileged
local service - the Docker engine's `\\.\pipe\docker_engine` or `/var/run/docker.sock` - so the
`curl` tool refuses every one (a `PathRefused` tool error naming `CURL_MCP_SOCKETS`) unless
`CURL_MCP_SOCKETS` lists it, even a socket file inside the root. For example
`CURL_MCP_SOCKETS=\\.\pipe\my-app` lets an agent run `["--npipe", "\\\\.\\pipe\\my-app", "http://localhost/"]`;
`CURL_MCP_SOCKETS=\\.\pipe\my-app-*` lets it use every pipe whose name starts so.

When a tool's output exceeds `CURL_MCP_MAX_RESPONSE_BYTES` it is cut and the result says so.

## When something goes wrong

The server answers a fault instead of disturbing the client (ADR-2073).

- Each tool call may take 300 seconds, or `CURL_MCP_CALL_TIMEOUT_SECONDS`. A call that runs longer is answered with a
  tool error and abandoned; a `curl` tool run cannot be stopped from outside and may go on in the background.
- A tool that crashes answers a tool error. A message that is not valid JSON-RPC is dropped or answered with an error,
  and the server keeps serving.
- After three tool calls that crashed or ran past the limit, every tool call answers that the tools are off line. Delete
  `curl-mcp-failures` from the `darkfactory` folder below to try again; a new server or client version does the same.

### Turn it off

Create the empty file `%LOCALAPPDATA%\darkfactory\tools-off` (without `LOCALAPPDATA`,
`~/.local/share/darkfactory/tools-off`) to turn off all darkfactory tools, this one included; delete it to turn them on
again. No restart is needed. To turn off only this server, remove its entry from the client's MCP configuration.

### Go back one release

Put the version before the one you run into the client's configuration, for example `"args":
["Surly.Curl.Mcp@1.0.4", "--yes"]`. For an installed tool the one command is
`dotnet tool update -g Surly.Curl.Mcp --version 1.0.4 --allow-downgrade`.

## Tested on

| Host | Release | What was checked |
| --- | --- | --- |
| Claude Code | 2.1.358, on Windows | `claude mcp list` starts the server and reports it connected. |

No other host release has been tried: not the two Claude Code releases before this one, and not VS Code or Visual Studio.
The tool calls themselves are tested by this repository's tests, not through a host.

## Set it up in an editor

### VS Code

Add to `.vscode/mcp.json` in the workspace (or the user's `mcp.json`):

```json
{
  "servers": {
    "curl": {
      "type": "stdio",
      "command": "dnx",
      "args": ["Surly.Curl.Mcp", "--yes"],
      "env": {
        "CURL_MCP_ROOT": "${workspaceFolder}"
      }
    }
  }
}
```

### Visual Studio

Add to `.mcp.json` in the solution folder (or `%USERPROFILE%\.mcp.json` for every solution):

```json
{
  "servers": {
    "curl": {
      "type": "stdio",
      "command": "dnx",
      "args": ["Surly.Curl.Mcp", "--yes"],
      "env": {
        "CURL_MCP_ROOT": "C:\\work\\my-project"
      }
    }
  }
}
```

`--yes` lets `dnx` fetch the package without asking.

## Package

`dotnet pack Hosts/Mcp/Curl.Mcp` produces a NuGet package of type `McpServer` (tool command `curl-mcp`), with `.mcp/server.json`
naming it `io.github.StewartScottRogers/Curl`, which points at one package per runtime identifier.
Every package is native AOT (ADR-0621): `Curl.Mcp.csproj` sets `PublishAot`, so `dotnet pack Hosts/Mcp/Curl.Mcp`
makes the tool package, and `dotnet pack Hosts/Mcp/Curl.Mcp -r <rid>` makes one runtime's package with its
native binary. AOT cannot cross-compile between operating systems, so `release.yml` packs each
runtime on a runner of its own OS, and `ci.yml`'s `mcp-pack` job packs and starts the native
binary of each of its runners' own runtimes.
