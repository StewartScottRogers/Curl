# ADR-1776: --replay matches the range asked for, and --http-file sends a <@ file

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7060 (fitness findings EXT-256, EXT-257)

Decided by Claude under Stewart's delegation.

## Context

The key of an exchange (ADR-1135 section 2) left the range out, so `--replay` answered `-r 5-9` with the bytes
recorded for `-r 0-4`, exit 0. A REST Client body line `<@ file` was sent as that text, and `QUERY url` and
`get url` were read as URLs (exit 6). ADR-1073 named neither.

## Decision

- The range a transfer asks for is part of the key's first line: `bytes=N-` for `-C` from an offset above 0, else
  `bytes=` and `-r`'s text. A transfer with neither keys as before. A range that was not recorded is exit 7, as
  any request not recorded. A range written with `-H` stays outside the key, as every header does.
- A body that is the one line `<@ path` sends the file's UTF-8 text with its variables substituted, the path
  taken as `< path`'s is. A file that cannot be read, or is not UTF-8, is exit 2. `<@encoding path`, and a `<@`
  line among other body lines, are exit 2 rather than sent as text.
- A method is read in any case and sent in upper case, and `QUERY` (the HTTP QUERY method) is one.

## Consequences

A recording made with `-r` or `-C` before this is not found again and must be recorded anew. A request whose
literal body begins a line with `<@` can no longer be written inline; `< path` sends such bytes.
