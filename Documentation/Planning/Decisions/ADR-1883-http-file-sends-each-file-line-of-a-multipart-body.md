# ADR-1883: --http-file sends each < and <@ line of a multipart body

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7286 (fitness finding EXT-257)

Decided by Claude under Stewart's delegation.

## Context

`< path` was read only as the whole body (ADR-1073), so the usual REST Client upload, a `multipart/form-data` body with
a `< ./file` line in a part, sent that text and exited 0.

## Decision

The `<` lines read are:

- the one line `< path` or `<@ path` that is a whole body, whatever its content type (ADR-1073, ADR-1776);
- in a body whose `Content-Type` header is `multipart/*`, every line that begins `< ` or `<@ `. The line is replaced by
  the file: all its bytes, UTF-8 or not, for `<`; its UTF-8 text with variables substituted for `<@`. The other lines
  and the line endings around them are sent as written. A file that cannot be read is exit 2, as is `<@encoding path`.

In any other body a `< path` line among other lines is text, sent as written, and a `<@` line is exit 2 (ADR-1776).

## Consequences

A multipart part cannot be written with a literal line that begins `< ` or `<@`.
