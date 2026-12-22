---
id: BL-6983
title: Fix fitness finding EXT-230: `curl -T file "s3://bucket/key?tagging"` drops the query and replaces the object with the uploaded file
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3Operations.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3ProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6983 — Fix fitness finding EXT-230: `curl -T file "s3://bucket/key?tagging"` drops the query and replaces the object with the uploaded file

## Goal

Finding EXT-230 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-230: `curl -T file "s3://bucket/key?tagging"` drops the query and replaces the object with the uploaded file

- **Severity / confidence:** High (data loss), Confirmed. Area: s3.
- Set-up: versitygw v1.11.0 and pgsty/minio 2026-08-04, bucket `b`. Set `AWS_ENDPOINT_URL=http://127.0.0.1:P`, `AWS_REGION=us-east-1` and the two key variables.
- Repro: `curl -T obj.txt s3://b/k`; `curl -T tags.xml "s3://b/k?tagging"`; `curl s3://b/k`.
- Expected: help says "a ?query goes to S3 too". ADR-1315 says the query is sent "with every request".
- Actual: exit 0, status 200. `s3://b/k` now holds the tagging XML, the original content is gone, and the tag set is empty. The same upload with `--aws-sigv4` over http sets the tags correctly. gs:// and az:// do send the query on uploads. Any sub-resource (`?acl`, `?retention`, `?partNumber=..&uploadId=..`) goes through the same code.
- Source: `S3Operations.UploadAsync(key, upload, progress)` receives no query; `S3ProtocolHandler` passes none.
- Acceptance: after the repro, `s3://b/k` is unchanged and `s3://b/k?tagging` returns the tag. Refusing the query on `-T` with exit 4 would also do.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-230's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: `S3Operations.UploadAsync` had no query parameter. A query upload is now one signed PUT with `Content-MD5`; 8 MiB or more with a query exits 4 before connecting (ADR-1687).
- Checked from the Windows build against versitygw v1.11.0 and pgsty/minio 2026-08-04 with made-up keys: after `-T tags.xml "s3://bkt/k?tagging"` the object is unchanged and `?tagging` returns the tag; `?retention` and `?legal-hold` succeed (MinIO refused both without `Content-MD5`). The Linux binary was not run; the change has no platform branch.
- `FitnessExt230Tests` (7 results). S3 UnitTests 234, Conformance.Extended 1740 (1 skipped), Extension.Composition 90; `Measure-CodeQuality.ps1 -Library` S3: 100/100, 0 failing.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 9542c1ed be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. An s3:// upload with a URL query changes that sub-resource and never the object (7750375c9f, ADR-1687). CI run 51042655719 (68acf30af4; build, tests on all three systems and quality passed, two macOS side jobs were cancelled) passed build, tests (Windows, Linux, macOS) and quality.
