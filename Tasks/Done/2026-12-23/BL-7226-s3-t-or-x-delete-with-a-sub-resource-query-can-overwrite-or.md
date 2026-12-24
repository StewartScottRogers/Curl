---
id: BL-7226
title: s3:// -T or -X DELETE with a sub-resource query can overwrite or delete the object
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7226 — s3:// -T or -X DELETE with a sub-resource query can overwrite or delete the object

## Goal

s3:// -T or -X DELETE with a sub-resource query can overwrite or delete the object no longer happens.

## Context

Found while working BL-7163. Measured on 2026-12-23 with MinIO (`pgsty/minio:RELEASE.2026-08-04T00-00-00Z`), the requests sent by curl 8.24.0 `--aws-sigv4` to `/bkt/k` (not by Curl itself; `S3Operations` sends the URL's query on its one request, as read in the code). Real AWS S3 was not tried.

- DELETE deleted the object with `?retention`, `?legal-hold`, `?attributes`, `?versioning`, `?uploads`, `?restore`, `?select`, `?policy`, `?lifecycle`, `?partNumber=1`, `?nonsense` and an all-zero `?versionId`. It kept it with `?acl` (501), `?torrent` (501), `?tagging`, `?uploadId=abc`.
- PUT with a Content-MD5 replaced the object with the body for `?attributes`, `?versioning`, `?uploads`, `?restore`, `?select`, `?policy`, `?lifecycle`, `?partNumber=1`, `?uploadId=abc`, `?nonsense`.

Decide which queries each verb sends (S3 operations that exist on an object: `tagging`, `acl`, `retention`, `legal-hold` for PUT; `tagging`, `versionId`, `uploadId` for DELETE) and refuse the rest with exit 4, keeping presigned and vendor parameters that select nothing in mind (ADR-1315, ADR-1687). `az://` took the same course in ADR-1799.

## Acceptance criteria

- [x] No query listed above can overwrite or delete the object; each refusal ends with exit 4 before any connection.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done by session lane 4 in the commit titled `fix(s3): BL-7226 ...` (ADR-1819).

- Cause: `S3Operations` sent any URL query on its PUT or DELETE and relied on the service to route it.
- `S3WriteQueryRefusal` sends only what the S3 API defines: `tagging`, `acl`, `retention`, `legal-hold` (with an optional `versionId`) or
  `partNumber` with `uploadId` on `-T`; `versionId`, `tagging` or `uploadId` on `-X DELETE`; presigned and `x-id` parameters beside them. An empty
  value and the all-zero `versionId` are refused too.
- Built curl against a loopback server that records requests, before and after: all 22 listed method and query pairs, and `versionId=`, were sent before and
  now end with exit 4 and no connection; the 8 defined ones are still sent. MinIO itself was not run again, nor real AWS.
- S3 tests 307, Composition 90, Conformance.Extended 1,751 passed (1 skipped); the S3 gate has no failing member.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a4a98db2 02a5ce78 c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51458264845 passed
