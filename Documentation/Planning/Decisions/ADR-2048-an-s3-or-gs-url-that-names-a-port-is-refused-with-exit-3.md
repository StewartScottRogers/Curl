# ADR-2048: An s3:// or gs:// URL that names a port is refused with exit 3

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7704, fitness finding EXT-344)

## Context

The host of `s3://bucket/key` and `gs://bucket/object` is the bucket (ADR-1090, ADR-1099). A port was dropped without
a word, so a user who wrote a MinIO address in the URL had the key ID, and an upload's bytes, sent to the cloud
service.

## Decision

A URL that names any port, the cloud's own included, ends with exit 3 (`URL using bad/illegal format`) before any
connection, and the message names the variable that does point at another server: `AWS_ENDPOINT_URL` or
`STORAGE_EMULATOR_HOST`. A bucket name cannot hold `:`, so no valid URL changes.

## Consequences

`S3ProtocolHandler` and `GcsProtocolHandler` check `CurlUrl.Port`, which is -1 for these schemes unless one is written.
