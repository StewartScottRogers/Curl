# ADR-1773 — A form file's size and openability are decided as curl 8.24.0 decides them

- **Status:** Accepted
- **Date:** 2026-12-22
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"; BL-7043, finding STD-553).
- **Amends** [ADR-0097](ADR-0097-a-form-file-that-cannot-seek-declares-the-length-curls-stat-gives-it.md) for `NUL`.

## Context

Measured with `Record-CurlExchange.ps1` against the official curl 8.24.0 Windows build:

| Case | curl 8.24.0 |
| --- | --- |
| `-F a=@n`, `n` locked (no sharing, or a byte range) | part head sent with `Content-Length` counting the file, then exit 26 `read error getting mime data` |
| `-F a=@NUL` | `Transfer-Encoding: chunked`, `Expect: 100-continue` |
| `--http1.0 -F a=@NUL` | exit 25 |
| `-T NUL` | chunked, `Expect: 100-continue` |

The Linux rows come from the fitness review's measurements: an unreadable file is sized and
fails at the send, `-T /dev/null` is chunked, and a `/proc` file under `;encoder=base64` is an
empty part.

## Decision

1. Under `MultipartFormBodyBuilder.ReadFailureWaitsForSend` (the curl tool), a file that does
   not open but exists is sized by `stat` (`UnopenedFileLength`), and its part's head is
   followed by a read that fails.
2. On Windows a file that cannot seek and is not a local named pipe declares no length.
3. An encoded file is read no further than the length it declared.
4. Off Windows, `-T` of a device under `/dev/` has no size.

## Consequences

- ADR-0097's named-pipe rule is unchanged. curl 8.24.0 was seen to refuse a named pipe under
  `-F` with exit 26; that is filed as its own task to measure.
