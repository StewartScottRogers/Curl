# ADR-1543: `--create-dirs` on Windows makes a directory whose full path is longer than MAX_PATH

- Status: Accepted
- Date: 2026-12-05
- Decided by Claude under Stewart's delegation (STD-290, BL-6388). Supersedes ADR-0964.

## Context

ADR-0964 made `--create-dirs` refuse a directory whose full path reached 248 characters, as curl 8.22.0's `mkdir`
did. curl 8.23.0 ("add Unicode and long-filename support to --create-dir") makes those directories, so the outside
fitness review of 2026-12-04 found a path of about 368 characters made by curl 8.23.0 and refused by Curl.

## Decision

The production `PhysicalOutputPaths` passes no `directoryPathLengthLimit` on any platform, so .NET's long-path
support makes the directory. The constructor parameter stays, so the limit is still testable on its own.

## Consequences

`curl --create-dirs -o <100>/<107>/<68>/f.txt URL` exits 0 and writes the file on Windows. ADR-0964 is superseded.

Measured 2026-12-05: Windows' own curl 8.23.0 (Schannel) makes the 337-character tree only where the OS has long
paths enabled (`LongPathsEnabled` = 1); with it 0 it prints `Error creating directory` and exits 23. Curl makes the
tree either way, which is the outcome the finding's acceptance check names.
