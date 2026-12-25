# ADR-1705 — An existing output file that receives credentials is restricted to its owner through its open handle

- **Status:** Accepted (completes ADR-1595)
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6996.

## Context

Fitness finding EXT-221: `--har`, `--log-file`, `--csharp` and `--powershell` created their files `0600`, but
`UnixCreateMode` applies only to a file the open creates, so a `0644` file that was there stayed `0644` while
credentials were written to it. The `--oauth2-token-cache` tightens an existing file by writing a temporary file and
renaming it over the old one.

## Decision

- Off Windows each of the four opens its file as before, then, before writing, sets the mode of the open handle to
  `0600` (`File.SetUnixFileMode`), in one place: `Curl.Core`'s `OwnerOnlyFile.RestrictToOwner`.
- Only a **regular file** (asked with `fstat`) with any access beyond its owner's is changed. `/dev/null`, a
  terminal, a pipe or a fifo is never changed; run as root, changing `/dev/null` would break the machine.
- A mode that cannot be changed (another user's file, a file system without modes) is left as it is, without a
  message, and the transfer goes on: the user may write the file, so refusing would break a working command.
- `/dev/stdout` redirected to a regular file is that file, so it becomes `0600` too: it receives the same secrets.
- Not the token cache's rename: it would replace `/dev/stdout`, a fifo or a symbolic link with an ordinary file and
  change the owner and hard links of a file the user named. The cache file is Curl's own; these are the user's.

## Consequences

Windows is unchanged. A script that relied on a group-readable `--har` or log file must widen it after the run.
`--libcurl` is left as curl has it, and `-o` and the other outputs curl itself has are unchanged.