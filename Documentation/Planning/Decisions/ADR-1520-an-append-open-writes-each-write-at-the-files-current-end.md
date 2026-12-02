# ADR-1520: An append open writes each write at the file's current end

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6174
- Decided by Claude under Stewart's delegation

## Context

curl opens a later `-Z` transfer's `-D` file, and a resumed `-o` file, with `fopen(file, "ab")`, so
each write lands at the file's end. `PhysicalFileSystem` used .NET's `FileMode.Append`, which only
starts at the end: each stream then keeps its own position. Measured on Windows (BL-6159): one append
open writes `AAA` and closes, a second opened beside it writes `BB`, and the file holds `BBA`.

## Decision

A `FileWriteMode.Append` open opens with `FileMode.OpenOrCreate`, unbuffered, and returns an
`EndAppendingStream`, which seeks to the end before each write of a seekable file. One process-wide
lock holds each seek and its write together.

Another process can still write between the seek and the write. The Windows C runtime, which curl's
Windows build appends through, also seeks and then writes. curl's Linux and macOS builds get `O_APPEND`,
which the runtime's `open` does not offer, and calling `fcntl` through P/Invoke is variadic. The shared
file the task is about is shared by transfers of one process, which the lock covers.

As under `fopen` "ab", a stream opened this way may cut the file below its length at open;
`FileMode.Append` refused that.

## Consequences

Two append streams on one file keep every write, in the order written. A first `-Z` transfer's
truncating open still writes at its own position, as curl's `fopen` "wb" does. An appended write is one
system call, which a resumed download pays once per chunk, as before for chunks over 4 KiB.
