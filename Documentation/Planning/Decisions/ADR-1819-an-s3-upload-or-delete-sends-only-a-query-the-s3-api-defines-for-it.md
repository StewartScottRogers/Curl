# ADR-1819: An `s3://` upload or delete sends only a query the S3 API defines for it

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7226
- Amends ADR-1315 and ADR-1687; the S3 form of ADR-1799.
- Decided by Claude under Stewart's delegation.

## Context

ADR-1687 sent an upload's URL query on its one PUT, assuming the service applies it to the sub-resource named, and `-X DELETE`
sent any query too. MinIO (`RELEASE.2026-08-04T00-00-00Z`), sent the same requests by curl 8.24.0, took many as a plain
PutObject or DeleteObject: PUT with `?attributes`, `?versioning`, `?uploads`, `?restore`, `?select`, `?policy`, `?lifecycle`,
`?partNumber=1`, `?uploadId=abc` or `?nonsense` replaced the object with the body, and DELETE with most of those, `?retention`,
`?legal-hold` or an all-zero `?versionId` deleted it. AWS itself was not tried.

## Decision

A query the Amazon S3 API reference defines for the method on an object is sent; any other is refused with exit 4 before any
connection. Names are compared with their case, as S3 does.

- `-T` sends `tagging`, `acl`, `retention` or `legal-hold` (one of them, without a value, and with an optional `versionId`), or
  `partNumber` with `uploadId`. The size limit of ADR-1687 stays.
- `-X DELETE` sends `versionId`, `tagging` (with an optional `versionId`) or `uploadId`.
- An empty `versionId`, `partNumber` or `uploadId` is refused, since a script's unset variable would otherwise act on the object.
  So is a `versionId` that is the all-zero UUID, which MinIO reads as the object's null version; `versionId=null` still names it.
- Parameters that select nothing are sent beside these or alone: `x-amz-*` (a presigned URL's signature and headers) except
  `x-amz-copy-source*`, `AWSAccessKeyId`, `Signature`, `Expires` and `x-id`.

Downloads and listings change nothing on the service, so their query is sent as before.

## Why

ADR-1687 feared that a list of sub-resources would go stale. It listed nothing to refuse; this lists what is allowed, so a stale
list refuses a new operation instead of destroying an object.

## Consequences

A vendor's own parameter on an upload or delete is refused. `S3WriteQueryRefusalTests` pins the lists.
