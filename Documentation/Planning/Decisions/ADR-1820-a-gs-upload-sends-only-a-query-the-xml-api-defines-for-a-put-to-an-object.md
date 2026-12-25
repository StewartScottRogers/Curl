# ADR-1820: A `gs://` upload sends only a query the XML API defines for a PUT to an object

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7227
- Amends ADR-1099; the Cloud Storage form of ADR-1819.
- Decided by Claude under Stewart's delegation.

## Context

`-T` sent any URL query on its one PUT Object (EXT-134), relying on the service to route it to a sub-resource. MinIO and Azurite
take a query they do not know as a plain object write (ADR-1819, ADR-1799), so an emulator could replace the object with, say,
an ACL document. No Cloud Storage emulator was tried, nor Cloud Storage itself; the lists below were read from the XML API
reference ("HTTP headers and common query string parameters for XML API") on 2026-12-23.

## Decision

`-T` sends one of these and refuses any other query with exit 4 before any connection. Names are compared with their case.

- `acl` or `retention`, without a value and with an optional `generation`.
- `compose`, without a value: it writes the object from others, which is what it asks for.
- `partNumber` with `uploadId`, or `upload_id` (a resumable upload), each with a value.
- Parameters that select nothing, beside these or alone: `userProject`, `x-goog-*` and `x-amz-*` (a signed URL's signature and
  headers) except their `copy-source`, `GoogleAccessId`, `AWSAccessKeyId`, `Signature` and `Expires`.

`generation` alone is refused. The reference defines it as the generation "to fetch"; the precondition on a write is the header
`x-goog-if-generation-match`. EXT-134 had it sent with an upload, where a service that ignores it would replace the live object.

## Consequences

Downloads and listings send their query as before. `GcsUploadQueryRefusalTests` pins the lists.
