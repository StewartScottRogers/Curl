# ADR-1627: curl-mcp confines pipes and sockets to an allow-list, CURL_MCP_SOCKETS (BL-6729)

Decided by Claude under Stewart's delegation.

## Status

Accepted, 2026-12-11.

## Context

`curl-mcp` confines every local file a tool reads or writes to `CURL_MCP_ROOT` (ADR-0548, ADR-0557,
ADR-0559). The `curl` tool also judged the values of `--npipe` (an extension option), `--unix-socket` and
`--abstract-unix-socket` as file paths. That is wrong in both directions:

- A Windows named pipe (`\\.\pipe\<name>`) never lies inside a folder, so every `--npipe` value was refused
  as "outside CURL_MCP_ROOT" and no agent could use a pipe (reported by the Surly book, 2026-12-11).
- An abstract Unix socket was refused outright, and a socket file inside the root was allowed only because
  of where it sat, though what matters is the service listening on it, not the bytes of a file.

Setting `CURL_MCP_ROOT=\\.\pipe\` to work round the first made every `curl` call fail with "An error
occurred invoking 'curl'.": Windows says `\\.\pipe\` exists as a folder, but the process's current
directory then reads `\\.\pipe` (no trailing separator) and the runner's working-directory guard throws.

A local pipe or socket is a door to a local service, often a privileged one: `\\.\pipe\docker_engine` and
`/var/run/docker.sock` give root-equivalent control of the machine, and many agents and daemons listen on
one. `CURL_MCP_ROOT` exists to bound what an agent can reach locally, so pipes and sockets cannot simply be
let through.

## Decision

1. The values of `--npipe`, `--unix-socket` and `--abstract-unix-socket` are local endpoints, never file
   paths: `CURL_MCP_ROOT` does not judge them, inside it or not.
2. A new environment variable, `CURL_MCP_SOCKETS`, lists the endpoints the `curl` tool may connect through,
   separated by the platform's `PATH` separator (`;` on Windows, `:` elsewhere). An entry matches a value
   equal to it, ordinally (letter case included); an entry ending in `*` matches every value starting with
   the text before it. Empty entries are ignored.
3. Unset (the default), every pipe and socket is refused before curl runs, with a `PathRefused` tool error
   whose text names the option, the value and `CURL_MCP_SOCKETS`, and says how to write it. The same rule
   applies to the three options wherever they appear: the tool's arguments, `--expand-` spellings and `-K`
   config files. Logic: `McpLocalEndpointAllowList`, `McpValuePath.IsLocalEndpoint`,
   `McpArgumentChecker.CheckPath`.
4. A `CURL_MCP_ROOT` that is a Windows device path (`\\.\...` or `\\?\...`) is refused at start-up, as a
   relative or missing folder already is, with a message naming `CURL_MCP_ROOT` and pointing at
   `CURL_MCP_SOCKETS`. The server never starts serving with a root its tools cannot work in.

Socket proxies (`--proxy socks5h://localhost/run/tor.sock`) keep today's rule: their path is checked against
the root (ADR-0564). The `transfer` tool has no pipe or socket field and is unchanged.

## Security trade-off

- **Refused by default, named by the operator.** The agent cannot reach any local service through a pipe or
  socket until the person who started the server lists it, so turning the server on never newly exposes
  Docker or another daemon. The cost is a one-line setting for those who want it; the refusal text says
  which variable and how.
- **Exact by default, prefixes on request.** Ordinal, whole-value matching cannot be widened by another
  spelling (`//./pipe/x`, a different letter case, `..` in a socket path, a symbolic link): those are simply
  not listed, so they fail closed. A `*` entry is an explicit choice to trust a family of names, and a lone
  `*` trusts every endpoint - the operator's decision, documented as such.
- **Not tied to the root.** Tying sockets to the root would have let a socket file the agent can see, or a
  symbolic link inside the root, decide access; the allow-list makes the decision independent of the file
  system. The cost is a stricter rule for one old case: a `--unix-socket` inside the root that was allowed
  before is now refused until listed.
- **Start-up refusal rather than a per-call refusal** for an unusable root keeps one rule for every bad root
  value (ADR-0548: a bad configuration stops the server before it serves), so a client never meets a server
  that starts and then fails every call.

## Consequences

- An agent can use `--npipe` (and the Unix socket options) through curl-mcp once the operator lists the
  endpoint; with the list unset the server is at least as strict as before, apart from the clearer message.
- The `curl` tool's description, `Curl.Mcp`'s README and `.mcp/server.json` document `CURL_MCP_SOCKETS`.
  `--ai-help` is unchanged: it describes curl's options, which behave as before.
