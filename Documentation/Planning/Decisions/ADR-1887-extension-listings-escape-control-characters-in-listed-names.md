# ADR-1887: Extension listings escape control characters in the names they list

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation (BL-7250)

## Context

The `s3://`, `gs://`, `az://` and `abfs[s]://` listings, `--webdav-list` and the `refused` lines of `--webdav-sync` print
one server-supplied name per line. A name holding CR or LF looked like two entries, a tab added a field to a
`--webdav-list` line, and ESC drove the terminal. A script may read a listed name back to fetch it.

## Decision

`ServerTextEscaping.EscapeListedName` writes each control character (C0, DEL and C1) as `\xHH`, HH being its code point,
as error messages do (BL-7167). A backslash that the name already holds before `x` and two hexadecimal digits is written
`\x5C`. Every other character is unchanged, so an ordinary name prints byte for byte as before.

A script gets the name back by replacing each `\xHH`, scanning left to right, with the character of code point HH: a
backslash left in the output is never one of those sequences. `\x80` to `\x9F` are code points, not UTF-8 bytes.

The `current` and `downloaded` lines of `--webdav-sync` hold local paths and are not escaped: the sync refuses a member
whose name holds a control character, and on Windows the path's backslashes are separators.

## Alternatives

- Escape control characters only: a name holding the text `\x0A` and one holding a line feed would print the same.
- Escape every backslash: changes ordinary names that hold one.
- Percent-encoding: a `%` before two hexadecimal digits is common in real keys and would have to change too.
- A NUL separator or a new option: the plain listing would still forge lines.
