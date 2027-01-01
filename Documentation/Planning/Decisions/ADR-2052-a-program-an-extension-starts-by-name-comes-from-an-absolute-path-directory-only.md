# ADR-2052: A program an extension starts by name comes from an absolute PATH directory only

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7711, fitness finding EXT-345)

## Context

`mcp+stdio://localhost/whoami` gave the bare name to `System.Diagnostics.Process`, which looks in the program's own
directory and the current directory before `PATH`, on Windows and off it. A file planted in the folder curl ran in, such
as a cloned repository, ran in place of the program meant. `--user-from-keychain` started `secret-tool` the same way on
Linux. curl 8.24.0 has neither feature, and its `lib` and `src` hold no call that starts a program (`exec*`, `posix_spawn`,
`popen`, `system`, `fork`, `CreateProcess`, `ShellExecute`), so there is no behaviour of its to match.

## Decision

`ProgramPathSearch` (`Curl.Extension.Abstractions.Programs`) turns a name into a full path before a program is started:

- Only the absolute directories of `PATH` are searched. Empty and relative entries (`.`, `bin`, `C:bin`) are skipped,
  also where a user wrote one on purpose: they name the current directory or one under it.
- Off Windows the file must have an execute permission, as a shell asks.
- A path from the root is started as it is. A relative path (`.\server.exe`) is refused, as a name that is not found is.
- A name not found ends `mcp+stdio` with exit 7 and reads as exit code 127 for a credential tool.

The MCP client, the OS credential store and the `curl-proto-<scheme>` search take their directories from it. The last
already searched only `PATH`, but listed its relative entries.

## Consequences

Curl's own directory and, on Windows, the system directories are searched only if they are in `PATH`. A batch file is
started by its full path, so its `%~dp0` is its own directory. A host that gives its own `IExtensionProcessStarter`
(ADR-1184) gets the name as written and looks it up itself. `/usr/bin/security` on macOS was and is a full path.
