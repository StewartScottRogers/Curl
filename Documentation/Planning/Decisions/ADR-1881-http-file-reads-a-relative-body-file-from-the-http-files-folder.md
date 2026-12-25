# ADR-1881: --http-file reads a relative body file from the .http file's folder

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7189 (fitness finding EXT-297)
- Decided by Claude under Stewart's delegation.

## Context

A `< ./b.txt` body line became `--data-binary @./b.txt`, so curl's arguments read it from the
current folder: another file of the same name was sent with exit 0. The VS Code REST Client,
which ADR-1073 follows, resolves such a path against the workspace root or the current .http
file, and `http-client.env.json` is already found beside the file.

## Decision

A relative path on a `<` or `<@` body line starts at the .http file's folder. A rooted path is
used as written. There is no workspace root to fall back on, so none is tried.

## Consequences

A .http file sends the same bytes from any current folder.
