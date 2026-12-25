# ADR-1880: A replaced state file keeps its exact mode when owner and group match

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7172 (fitness finding STD-608)
- Amends the temporary file's mode in ADR-1368.
- Decided by Claude under Stewart's delegation.

## Context

ADR-1368 created the temporary file that replaces the `-c`, `--hsts` or `--alt-svc` file with
the old mode and owner read and write, narrowed by the umask. So a jar of mode 0660 became 0640
under umask 022, and a jar of another group became readable by the saver's primary group.

`curlimages/curl:8.24.0`, run as uid 1234 with supplementary group 5555: a file of the same
owner and group kept 0660, 0666, 2660 and 0600 under umask 022 and 077; a file of group 5555
became 0600 in group 1234 under `--hsts` and, over plain HTTP, `-c` and `--alt-svc`.

## Decision

As libcurl's `Curl_fopen`: off Windows the temporary file is created 0600, `fstat` gives its
owner and group, and only when both are the replaced file's is it given that file's exact mode
with `fchmod` (`File.SetUnixFileMode`). When the mode cannot be set, the temporary file is
deleted and the open fails, so the old file stays. Windows is unchanged.

## Consequences

The mode no longer depends on the umask for an existing file. A new file still gets
`0666` narrowed by the umask, since the path is created first and its mode then copied.
