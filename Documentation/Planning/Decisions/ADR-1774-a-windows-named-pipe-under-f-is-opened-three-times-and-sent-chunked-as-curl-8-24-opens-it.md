# ADR-1774 — A Windows named pipe under `-F` is opened three times and sent chunked, as curl 8.24.0 does

- **Status:** Accepted
- **Date:** 2026-12-23
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"; BL-7135).
- **Supersedes** [ADR-0097](ADR-0097-a-form-file-that-cannot-seek-declares-the-length-curls-stat-gives-it.md).

## Context

ADR-0097 measured curl 8.21.0, which declared a named pipe's instance count as its length.
Measured again against the official curl 8.24.0 Windows build with a `NamedPipeServerStream`
server that serves each instance once, `-F f=@//./pipe/name` (and `f=<...`):

| Server instances | curl 8.24.0 |
| --- | --- |
| 1 | exit 26 `Failed to open/read local data from file/application`, no connection |
| 2 | request head and part head sent `Transfer-Encoding: chunked`, then exit 26 `read error getting mime data` |
| 3 or more | chunked, `Expect: 100-continue`, the third instance's bytes, exit 0 |

So curl opens the pipe three times (libcurl's `curl_mime_filedata` sizes it, opens it to see
that it can, and opens it again to read), each open uses an instance up, and the size is
unknown.

## Decision

1. A file that cannot seek declares no length, on every platform.
2. On Windows a local named pipe (`\\.\pipe\name` or `\\?\pipe\name`) is opened, closed,
   opened, closed and opened again before it is sent (`MultipartFormBodyBuilder`). A second
   open that fails is curl's open failure; a third is its read failure.
3. `UnseekableFileLength` is removed; `WindowsNamedPipePath` says which path is a pipe.
4. The third open is read as C's `fread` reads it (`FillingPipeReadStream`): each read fills the
   buffer until the pipe ends, and what follows joins the same chunk, as curl sends it.

## Consequences

- The usual one-instance pipe is refused, as curl refuses it, where Curl used to send it.
- Against a server that makes new instances as old ones close, which open finds one depends
  on timing, in curl as here.
