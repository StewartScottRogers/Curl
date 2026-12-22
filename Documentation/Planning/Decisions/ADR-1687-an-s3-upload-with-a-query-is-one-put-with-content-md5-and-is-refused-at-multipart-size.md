# ADR-1687: An s3:// upload with a query is one PUT with Content-MD5, and is refused at multipart size

Status: Accepted. Date: 2026-12-22. Task: BL-6983.

Decided by Claude under Stewart's delegation.

## Context

ADR-1315 says the URL's query is sent with every request, but `-T` dropped it, so `curl -T tags.xml "s3://bucket/key?tagging"`
replaced the object with the tagging XML (fitness finding EXT-230). An upload of 8 MiB or more is a multipart upload, whose
requests carry their own query (`uploads`, `partNumber`, `uploadId`).

## Decision

- A `-T` upload smaller than a part sends the URL's query, signed, on its one PUT, as the other operations do.
- That PUT also carries a signed `Content-MD5` of the body: the Amazon S3 API reference requires it for PutObjectRetention
  and PutObjectLegalHold, and MinIO answers `MissingContentMD5` without it. An upload with no query is unchanged.
- An upload of 8 MiB or more with any query is refused with exit 4 before any connection.

## Why

A sub-resource upload must never turn into an object write. A multipart upload can only write an object, and the client
cannot know which query parameters name a sub-resource (a list of them would go stale), so every query is refused rather
than some being dropped or merged into the multipart requests. Sub-resource documents (tags, ACL, retention) are far
smaller than a part. A hand-built UploadPart (`?partNumber=&uploadId=`) of 5 MiB to under 8 MiB still works.
