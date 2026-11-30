# ADR-1521: `-Z` keeps an unseekable first-batch `-F` body for the transfer that sends it

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6179
- Decided by Claude under Stewart's delegation

## Context

Under `-Z`, Curl builds the `-F` body of each first-batch transfer at set-up, so that a file that cannot be
opened abandons the batch with exit 26 (BL-6043), then closed it, and the transfer built it again. For a
named pipe off Windows that close ends the writer, and the second open waits for another writer.

curl 8.22.0 does not open a form file at set-up: `curl_mime_filedata` (`lib/mime.c`, read, not measured)
only calls `stat` and checks read access, and the file is opened when the body is sent.

## Decision

A set-up body that cannot be sought, as one holding a named pipe cannot, is kept, one per option group and
body kind (form or mail message). The group's first send takes it instead of building another, a later
set-up of the group (a globbed URL) builds none while it is kept, and one no transfer took is closed at the
run's end. A body that can be sought is closed and built again, as before. This matches what Curl does for
a first-batch `-T` pipe (BL-6173).

Opening only at send, as curl does, would need a way to check a file without opening it that
`IFileSystem` does not have; keeping the open body sends the same bytes.

## Consequences

Off Windows the set-up open of a pipe waits for its writer before the rest of the batch is set up, where
curl would wait only when it sends. A further send of the same group (another glob match, a `--retry`
attempt) opens the pipe again.
