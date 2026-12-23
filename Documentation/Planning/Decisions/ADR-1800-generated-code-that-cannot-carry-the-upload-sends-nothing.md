# ADR-1800 — `--csharp` and `--powershell` code that cannot carry an upload sends nothing

- **Status:** Accepted
- **Date:** 2026-12-23

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7188 (finding EXT-296). Amends ADR-1138.

## Context

ADR-1138 wrote the method of a `-T` upload but no body. Run, that code sent an empty `PUT` and emptied the remote file.

## Decision

- A seekable `-T` file of 1 MiB or less is read ahead and written into the code, as a `-F` form already was.
- Otherwise (standard input, a larger or unseekable body), and for any upload with `-C` or `-r`, the whole program or
  script is one `throw` with the reason. Not only that request: the requests before it (a `DELETE`, say) may depend on
  the upload that would not follow.
- `-b name=value` strings are sent as `Cookie`; cookies read from `-b` files are named in a comment.

## Consequences

The transfer curl runs is unchanged. Code for a large or streamed upload is not runnable and says so.
