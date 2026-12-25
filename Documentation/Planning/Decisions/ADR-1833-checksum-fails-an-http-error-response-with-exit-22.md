# ADR-1833: `--checksum` fails an HTTP error response with exit 22, not exit 61

- Status: Accepted; amends ADR-1096
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7186, EXT-294)

## Context

Without `-f` a 503 is a successful transfer whose body is an error page. `--checksum` hashed it as the download and failed with
exit 61, which `--retry` does not retry, so `--checksum` turned `--retry` off for every transient HTTP status.

## Decision

When the digest differs and an `http` or `https` response status is 400 or above, the transfer fails with exit 22 and
`The requested URL returned error: <status> (--checksum verifies no error response)`. `--retry` retries exit 22 for a
transient status, as it does without `--checksum`. A success status with another digest stays exit 61, and a body with the
expected digest succeeds whatever its status.

Passing the error page through as a success was rejected: a script would take exit 0 to mean the file was verified.

## Consequences

- A 404 under `--checksum` without `-f` is exit 22, where it was 61.
- The error page is still written to the output, as before.
- An FTP reply of 400 or above on a transfer that otherwise succeeded stays exit 61.
