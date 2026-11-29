# ADR-1481: A transfer that fails at setup writes no cookie jar, and some write no cleanup file at all

- **Status:** Accepted
- **Date:** 2026-11-28
- **Decided by:** Decided by Claude under Stewart's delegation
- **Task:** BL-6109 (fitness finding STD-236)

## Context

The runner wrote the `-c` jar, the `--alt-svc` file and the `--hsts` file after every transfer it
reported, including ones that failed before they were performed. A missing `-F` or `-T` file so
replaced an existing jar with its three header lines, losing the cookies in it. curl does not.

curl 8.21.0 (mingw, Schannel) was measured on Windows on 2026-11-28 against `http://127.0.0.1:1/`
with `-c`, `--hsts` and `--alt-svc`:

| Ends with | Jar | HSTS and alt-svc files |
|---|---|---|
| `-F` or `-D` file, resumed `-o` file or `--create-dirs` directory that fails, URL rejected | not written | not written |
| `-T` file that cannot be opened, refused `--interface`, too-long `-b` string, `--skip-existing` | not written | written |
| failed connect, bad proxy, bad `--resolve` entry, disabled protocol | written | written |

## Decision

The runner follows that table. `RunningTransferState.EndedBeforeLibcurlWasSetUp` marks the first row
and `EndedBeforeBeingPerformed` the second; `CurlCommandRunner.WriteCleanupFilesAsync` reads them.

Cases not measured are placed with the nearest measured one: a refused `-T` URL, remote name, IPFS or
`--etag-save` directory failure, and a `-F` form that fails for another reason, go in the first row;
a refused `--ech` or `--engine`, and a `-Z` transfer never started, in the second.

An `http` or `https` transfer of a `-Z` first batch that is abandoned, or one with a refused
`--interface` or `--ech`, reads its `--alt-svc` file before it is reported, so the file is written as
curl writes it: created when missing, and otherwise rewritten with its unexpired entries (BL-6122).
curl 8.22.0 (mingw, Schannel), measured on Windows on 2026-11-28, does so for `-Z -T` and
`--interface`, and for a `-Z` transfer set up before a later `--next` group's `-F` file fails; it
writes none for a `file` URL, nor for an `http` URL after the one that abandoned the batch. That
build refuses `--ech` while parsing (exit 2, no file), so `--ech` follows `--interface`. A `-Z`
transfer that was never in the first batch opens no alt-svc cache.

curl also drops the entries already in an `--hsts` file in some second-row cases, because it writes a
cache it never loaded. Curl keeps what it has read, as before: this decision changes which files are
written, not their contents.

## Consequences

An existing cookie jar survives a command that fails at setup. `Libcurl` handles are unchanged: the
change is the curl tool's, in `Curl.Console`.
