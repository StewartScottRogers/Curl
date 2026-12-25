# ADR-1678: A state file is not truncated before its replacement is made

- Status: Accepted
- Date: 2026-12-21
- Task: BL-6977 (fitness finding STD-521)
- Supersedes the truncating open of ADR-1368.
- Decided by Claude under Stewart's delegation.

## Context

ADR-1368 followed curl 8.18.0: off Windows, saving the `-c`, `--hsts` or `--alt-svc` file
first opened the path with truncation, then made the temporary file that is renamed over it.
When the temporary file could not be created, or the path was a link, the old content was
already gone, with exit 0 and no message. curl 8.24.0 preserves it.

`curlimages/curl:8.24.0` was run as uid 1234 against a loopback server, saving all three
files at once. Every case exited 0 and printed nothing:

| Case | What curl 8.24.0 left |
| --- | --- |
| Folder not writable | The old file and content |
| Symbolic link to a file, or a hard-linked file | A new regular file at the path; the target or other name keeps its content |
| Dangling symbolic link | The target created empty; a new regular file at the path |
| File of mode 0444 or 0000 | The old file and content |
| Missing file | Created |
| FIFO, `/dev/null` | Written in place |

## Decision

Off Windows `PhysicalFileSystem` opens the path for writing with `FileMode.OpenOrCreate`,
not `FileMode.Create`, before it decides whether to replace it. The rest of ADR-1368 stands,
and so does ADR-1385 for Windows, which never opens an existing file.

## Consequences

The same build of Curl, run beside curl 8.24.0 as uid 1234 in a container, left the same
files, modes, sizes and contents in every case above. A read-only or unreadable file is
still not replaced, because the open for writing fails.
