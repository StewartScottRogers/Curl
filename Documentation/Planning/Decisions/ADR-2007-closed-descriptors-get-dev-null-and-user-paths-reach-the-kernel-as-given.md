# ADR-2007 — Closed standard descriptors get /dev/null, and a user's path reaches the kernel as given

- Status: Accepted
- Date: 2026-12-27
- Task: BL-7473, BL-7476, BL-7475
- Decided by Claude under Stewart's delegation.

## Context

Measured on Linux against curl 8.24.0 (findings STD-629, 631, 632, 633):

- curl's `main_checkfds` opens `/dev/null` on each of descriptors 0 (read), 1 and 2 (write) that is
  closed, so `2>&-` and `>&-` change nothing but where the bytes go. Curl exited 2 and 23.
- curl gives a path to `open(2)` as the command line's bytes. .NET resolves `..` by text first, so
  after a symlinked directory another file was written, and writes a byte that is not UTF-8 as
  U+FFFD.

## Decision

- Off Windows, before anything else, `StandardDescriptorReopening` puts `/dev/null` on every standard
  descriptor that was not inherited and replaces the program image with itself (`execv`, the same
  argument bytes). Restarting is needed because the .NET runtime has already taken the free numbers
  for its own pipes: writing over them would break the runtime. The process id and exit status stay.
  `execv` fails only if the binary is gone; the run then goes on as before (ADR-0869, ADR-0870).
  This supersedes ADR-0870's `1>&-` behaviour, which was measured on curl 8.18.0.
- `PathAsGivenFiles` (Protocol.Abstractions, beside `RawBytePath`) passes a path to `open`, `stat`,
  `unlink` and `rename` as bytes when, off Windows, it has a `..` segment or a byte that is not UTF-8.
  Every other path, and every path on Windows, goes through .NET as before.
- Text that goes on the wire or into a variable keeps the byte: query from `-G -d`, `-T`'s appended
  name, `-F` text values, `-r`, and an imported environment variable (`getenv(3)`).

## Consequences

- A new read, write or probe of a user-named path uses `PathAsGivenFiles` (or `IFileSystem`), not
  `File` or `Directory`.
- A directory listing (`--krb5` credential directories, `--capath`) and `--output-dir`'s length check
  still use .NET: no difference was found through them.
