---
id: BL-7079
title: Keep a URL query on an az:// or abfs:// upload from writing or truncating the object
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureBlobOperations.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureDataLakeOperations.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7079 — Keep a URL query on an az:// or abfs:// upload from writing or truncating the object

## Goal

An upload to an `az://` or `abfs://` URL with a sub-resource query, such as `?comp=tags`, changes that sub-resource or is refused, and never writes or truncates the object.

## Context

The Azure form of EXT-230 (BL-6983, ADR-1687), reported by that task's lane from reading the code, not run: the URL query is appended to the block, block-list and Data Lake create requests, so a sub-resource upload may overwrite the object. Confirm it first; if it cannot happen, record why and close.

## Acceptance criteria

- [ ] Tests show an upload with a sub-resource query leaves the object's data alone, below and above the block-upload size, for `az://` and `abfs://`.
- [ ] A SAS token in the query still works for an ordinary upload.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: af3709a8 61ab77ee c271975f efc6e1b7.
