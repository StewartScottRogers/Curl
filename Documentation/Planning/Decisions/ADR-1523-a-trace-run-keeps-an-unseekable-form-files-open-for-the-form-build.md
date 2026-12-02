# ADR-1523: A `--trace` run keeps an unseekable `-F` file's open for the form build

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6184
- Decided by Claude under Stewart's delegation

## Context

Under `--trace` or `--trace-ascii`, Curl opens each `-F` file before the trace file opens, to take its size
before a trace naming it truncates it (AF-0982), then closed it and built the form with a second open. For a
named pipe off Windows that close ends the writer, and the second open waits for another writer.

curl 8.22.0's `curl_mime_filedata` (`lib/mime.c`, read, not measured) only calls `stat`, so it never opens
the pipe to size it.

## Decision

A sizing open that cannot be sought is not closed: it is kept, by path and in part order, and
`MultipartFormBodyBuilder` takes it (`takeFileOpenedBeforeTrace`) in place of opening that path. Any build
takes it, the `-Z` set-up build included, whose unseekable body ADR-1521 then keeps for the send. One that no
build took is closed at the run's end. This matches what Curl does for a `-T` pipe (BL-6178).

## Consequences

Off Windows the sizing open of a pipe waits for its writer before the trace file opens, where curl would wait
only when it sends. A pipe named by two parts is opened twice, once for each, as without a trace.
