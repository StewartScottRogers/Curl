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
completed: 2026-12-22
---
# BL-7079 — Keep a URL query on an az:// or abfs:// upload from writing or truncating the object

## Goal

An upload to an `az://` or `abfs://` URL with a sub-resource query, such as `?comp=tags`, changes that sub-resource or is refused, and never writes or truncates the object.

## Context

The Azure form of EXT-230 (BL-6983, ADR-1687), reported by that task's lane from reading the code, not run: the URL query is appended to the block, block-list and Data Lake create requests, so a sub-resource upload may overwrite the object. Confirm it first; if it cannot happen, record why and close.

## Acceptance criteria

- [x] Tests show an upload with a sub-resource query leaves the object's data alone, below and above the block-upload size, for `az://` and `abfs://`.
- [x] A SAS token in the query still works for an ordinary upload.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- 2026-12-22: Confirmed from the requests the library records (fake connector, not Azure or an emulator): a block upload sent the URL's `comp` beside its own on every block, and a Data Lake upload sent it on the truncating Path Create. Fixed in `AzureBlobOperations` and `AzureDataLakeOperations` (ADR-1700): `az://` below the block size still PUTs to the sub-resource; the rest is refused with exit 4 before connecting, and a SAS token still passes. Commit: `fix(extensions): BL-7079`. `Measure-CodeQuality.ps1 -Library` for the library: 0 failing members.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: af3709a8 61ab77ee c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51153840884 (6589ce7658) passed build, fast tests and quality on Windows and build and tests on Linux. macOS is not yet run: no runner was free.
