---
id: BL-6289
title: Do not percent-encode the path again for aws-sigv4 s3express (case 2418)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Authentication.UnitLibrary/AwsSigV4UriEncoding.cs, Curl.Authentication.UnitTests/AwsSigV4SignerTests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6289 — Do not percent-encode the path again for aws-sigv4 s3express (case 2418)

## Goal

Upstream cases test2418 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the Authorization header differs: the canonical path of an s3express service is encoded once.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2418: test2418 fails: <verify><protocol> differs at byte 210 (line 3): expected "Authorization: AWS4-HMAC-SHA256 Credential=user/19700101/us-east-2/s3express/aws4_request, SignedHeaders=host;x-amz-content-sha256;x-amz-date, Signature=5b...
- curl 8.23.0 source to compare: lib/http_aws_sigv4.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test2418 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Cause: the S3 canonical-path rule (path signed as sent, not encoded again) listed s3, s3-express and s3-outposts, but curl 8.23.0 and test2418 use the service name s3express. Added s3express (kept the others). Case 2418 passes through the manual runner; ratchet 2065 passed 0 failed; Curl.Authentication.UnitTests 1074 passed 0 failed; build -warnaserror clean. Measure-CodeQuality.ps1 -Library Curl.Authentication.UnitLibrary: 0 failing members (the first run found CanonicalPath at complexity 12, fixed by extracting IsS3Service). Upstream lib/http_aws_sigv4.c was not on disk, so the fix follows the case name and expected signature.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 2bb6c1d2 3e765149.
- 2026-12-03: Doing -> Done. Fixed: s3express signs the path as sent; case 2418 passes
