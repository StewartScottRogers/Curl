# ADR-1876 — Generated code writes `Authorization` only where curl sends one before any challenge, and carries `-z`

- **Status:** Accepted
- **Date:** 2026-12-23

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7249. Amends ADR-1138.

## Context

`--csharp` and `--powershell` wrote `-u` credentials as `Basic` whatever scheme the command line asked for, so code for
`--digest`, `--ntlm`, `--negotiate`, `--anyauth` or `--aws-sigv4` sent the password where curl does not. They wrote
nothing for `-z`.

## Decision

- `Basic` is written only when Basic is the one scheme allowed; `Bearer` only when the scheme is Bearer alone.
  Otherwise, and when curl signs the request (`--aws-sigv4`, `--httpsig`), no `Authorization` field is written and a
  comment names what was left out. An `-H "Authorization: ..."` field is written as given, with no comment.
- The answer to a challenge is not generated: `HttpClient`'s own credential handling would also answer a Basic
  challenge, which `--digest` and `--ntlm` never do.
- `-z` writes `If-Modified-Since` or `If-Unmodified-Since`, unless `-H` gave that field. curl also checks the
  response's `Last-Modified` itself; the code does not, and a comment says so.
- Left out rather than refused (unlike ADR-1800): a request without credentials is rejected by the server and changes
  nothing there.

## Consequences

Code for a challenge or signed command line is answered `401` by a server that requires authentication. On Windows curl
refuses a `-z` date outside 1969-12-31 12:00 to 3001-01-01 20:59:59 UTC with exit 43; the code sends it.
