# ADR-2053: On Windows a program started by name is found through the startable PATHEXT extensions

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7712, fitness finding EXT-346)

## Context

`mcp+stdio://localhost/npx` is ADR-1074's example of a name looked up in `PATH`. On Windows npm installs `npx.cmd`
beside `npx`, a shell script Windows cannot start, and ADR-2052's search added only `.exe` to a name, as `CreateProcess`
does, so `npx` was not found.

## Decision

On Windows `ProgramPathSearch` looks in each `PATH` directory, in order, for the name itself when it has an extension, and
then for the name with each of `PATHEXT`'s extensions added, in their order. Only `.com`, `.exe`, `.bat` and `.cmd` are
added, because Windows starts no other file without a shell. Without `PATHEXT` they are added in that order.

The refusal of arguments unsafe for cmd.exe (ADR-1248) is applied to the file found as well as to the name in the URL,
since `npx` may turn out to be `npx.cmd`.

## Consequences

`mcp+stdio://localhost/npx` and `.../npx.cmd` start the same file by its full path. An argument with one of
`& | < > ^ " %` cannot be given to a server found as a batch file: the transfer ends with exit 7.
