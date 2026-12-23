---
id: BL-7227
title: gs:// -T with a sub-resource query is not known to leave the object intact
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/GoogleCloudStorage]
requirement: none
created: 2026-12-23
completed:
---
# BL-7227 — gs:// -T with a sub-resource query is not known to leave the object intact

## Goal

gs:// -T with a sub-resource query is not known to leave the object intact no longer happens.

## Context

Found while working BL-7163, read in the code only: `GcsOperations.UploadAsync` sends the URL's query on its one PUT, so `-T acl.xml gs://bucket/key?acl` relies on the service to route it to the sub-resource. The same assumption was wrong on Azurite (BL-7163) and on MinIO for several S3 queries. No Cloud Storage emulator was tried. Check the XML API reference for which queries a PUT Object accepts and refuse the rest. `gs://` refuses `-X DELETE` already.

## Acceptance criteria

- [ ] A `?query` that the XML API does not define for PUT is refused with exit 4 before any connection.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins the behaviour.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4fb20978 02a5ce78 c271975f efc6e1b7.
