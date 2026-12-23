# ADR-1775: s3 grows its part size to fit 10,000 parts, and storage downloads hold to --max-filesize

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7059 (fitness findings EXT-252, EXT-253)

Decided by Claude under Stewart's delegation.

## Context

S3 takes at most 10,000 parts per multipart upload, so fixed 8 MiB parts failed with `InvalidArgument` after
78.1 GiB had been sent. `s3`, `gs`, `az`, `abfs` and `oci` ignored `--max-filesize`.

## Decision

- An upload whose length is known is sent in parts of 8 MiB, or of the smallest size that keeps it within
  10,000 parts, as `az` sizes its blocks (ADR-1213). Each part is held in memory, at most 525 MiB for the
  largest object. A length above 5 TiB, the largest object S3 stores, is exit 25 before the upload starts.
- An upload of unknown length (standard input) stays at 8 MiB parts and stops with exit 25 before part
  10,001. Growing parts as it goes was not chosen: it spends memory on a length nobody has stated.
- `s3`, `gs`, `az`, `abfs` and `oci` hold what they write to `--max-filesize` with exit 63, through
  `WholeResultTransfer.RunWithinMaxFileSizeAsync`, which leaves `-r` and `-C` to the handler. A download whose
  `Content-Length` is over the limit writes nothing, as over https; so does an `oci` result, which is one write.
  A listing or a body of no stated length writes what fits before the write that would pass the limit.

## Consequences

A script that passed `--max-filesize` to these schemes and got a larger object now gets exit 63.
