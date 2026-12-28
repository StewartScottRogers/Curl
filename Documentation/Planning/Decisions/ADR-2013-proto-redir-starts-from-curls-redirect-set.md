# ADR-2013: `--proto-redir` starts from curl's redirect set, and `all` there names no extension scheme

- Status: Accepted
- Date: 2026-12-28
- Decided by Claude under Stewart's delegation (BL-7530).

## Context

`CommandLineProtocolSet` read `--proto` and `--proto-redir` from the same starting set: every scheme curl knows and,
with extensions on, every scheme they serve. So `--proto-redir -ftp` or `+scp` let a server's redirect reach `file://`,
and Curl printed a local file that curl 8.24.0 refuses to read (measured on Windows and Linux). curl starts
`--proto-redir` from `http`, `https`, `ftp` and `ftps`, afresh for each occurrence, and `all` is its built-in protocols.

## Decision

- `--proto-redir` starts from curl's redirect set, as measured. This supersedes ADR-1545 where it says both options start
  from the same schemes.
- In `--proto-redir`, `all` is curl's schemes only. An extension's scheme is followed to only when the value names it:
  the server picks a redirect's target, so none is allowed by a word written before the extension existed.
- `CURLOPT_PROTOCOLS_STR` and `CURLOPT_REDIR_PROTOCOLS_STR` `all` are libcurl's schemes; before, the engine read it as
  a scheme named `all` and refused everything.

## Consequences

`--proto` is unchanged. Someone who redirects to an extension scheme names it, as in `--proto-redir +s3`.
A redirect still has to be allowed by `--proto` too.
