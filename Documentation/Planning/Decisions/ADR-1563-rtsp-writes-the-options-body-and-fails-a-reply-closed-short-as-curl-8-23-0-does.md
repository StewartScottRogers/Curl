# ADR-1563: RTSP writes the OPTIONS body and fails a reply closed short, as curl 8.23.0 does

- Status: Accepted
- Date: 2026-12-09
- Decision: Decided by Claude under Stewart's delegation (BL-6555, fitness finding STD-369)

## Context

curl 8.22.0 and earlier read the curl tool's `OPTIONS *` reply body and threw it away (ADR-0169, BL-2789,
BL-6293), and treated a connection closed before `Content-Length` bytes had arrived as success (BL-591). The
outside fitness review of 2026-12-08 (STD-369) measured curl 8.23.0, the target (ADR-1528), against three
mock replies to `curl -m 3 rtsp://.../x -o o.bin`: a complete `Content-Length: 5` body gives `o.bin` = `hello`;
a body closed short gives exit 18 `transfer closed with 45 bytes remaining to read` with the 5 bytes written;
a body held open gives exit 28 with response code 200 and the 5 bytes written.

## Decision

- The tool's `OPTIONS *` writes its reply body to the output like a libcurl `OPTIONS` (unless `-I`).
- A body closed before its `Content-Length` fails with exit 18 and `transfer closed with N bytes remaining to
  read`, the bytes that arrived written and counted; a `CSeq` mismatch (85) still wins, as curl checks it when
  the head ends.
- A transfer `-m` ends while reading the body keeps the reply's report, so `%{response_code}` is the status.

## Consequences

This supersedes the 8.22-era "read and discard" and "short body is success" rules in ADR-0169 and BL-591 for
the body. The body's absence from `-o` files under 8.22 no longer holds.
