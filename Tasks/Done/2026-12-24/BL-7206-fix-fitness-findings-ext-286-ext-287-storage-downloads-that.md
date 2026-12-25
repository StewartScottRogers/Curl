---
id: BL-7206
title: Fix fitness findings EXT-286, EXT-287: storage downloads that ignore -R and --compressed, and uploads closed early that exit 2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Http/S3HttpClientConnection.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Http/GcsHttpClientConnection.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Http/AzureStorageHttpClientConnection.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7206 — Fix fitness findings EXT-286, EXT-287: storage downloads that ignore -R and --compressed, and uploads closed early that exit 2

## Goal

Findings EXT-286, EXT-287 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-286 [Low] (new): `-R` and `--compressed` are silently ignored by storage downloads

- **Severity / confidence:** Low. Confirmed.
- **Platforms:** `-R`: Windows (s3, gs, abfss) and Linux (s3). `--compressed`: s3, Windows. az and oci were not checked for either.
- **Repro:** `curl -R s3://b/k -o f`, where the server sends `Last-Modified: Wed, 01 Jan 2020 00:00:00 GMT`; and `curl --compressed s3://b/k` for an object with `Content-Encoding: gzip`.
- **Expected:** honoured or refused. ADR-1557: "An option a scheme cannot honour is refused, never silently ignored."
- **Actual:** exit 0. `f` has the current time (over `http://` the same option gives 2020-01-01). The gzip bytes are written undecoded.
- **Likely source:** the storage handlers return no remote time and never read the compression option.
- **Acceptance:** `f` has the `Last-Modified` time and the body is decoded, or each option exits 4.

### EXT-287 [Low] (new): An upload whose connection the server closes early exits 2 on s3, gs and az

- **Severity / confidence:** Low. Confirmed: Windows (s3, gs, az), Linux (s3).
- **Set-up:** a server that answers 403 after the request head and closes without reading the body. MinIO did this itself for an 8,388,607-byte `?tagging` upload.
- **Repro:** `AWS_ENDPOINT_URL=http://127.0.0.1:P AWS_REGION=us-east-1 curl -T 7MBfile s3://b/k`
- **Expected:** the server's error with exit 22, or a send/receive failure (55 or 56). `http://` and `oci://` give 56 here.
- **Actual:** `curl: (2) Unable to write data to the transport connection: …`. Exit 2 means failed initialisation, and the server's reason is lost.
- **Likely source:** `S3HttpClientConnection`, `GcsHttpClientConnection` and `AzureStorageHttpClientConnection` appear not to catch the write `IOException`.
- **Acceptance:** exit 22 with the server's message, or 55/56.

## Acceptance criteria

- [x] EXT-286's acceptance check holds on the platforms it names.
- [x] EXT-287's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-24 (session lane 7): fixed on `work/dark-factory` in the `fix(extended): BL-7206` commit, ADR-1900.
  Both reproduced with the built curl first. Cause: the storage handlers returned no remote time and never looked
  at `--compressed`, and their connections let a write's `IOException` escape as exit 2. Now `-R` keeps the
  response's `Last-Modified`, `--compressed` exits 4, and a send the server stops reading ends with the server's
  refusal (exit 22) or exit 55; Cloud Storage and Azure also report a reset during a read as exit 56.
- The change is wider than `touches`: `UnsentRequestOptionRefusal` (Protocol Abstractions, so `oci://` refuses
  `--compressed` too) and each scheme's reader, failure, head reporter and handler.
- Not done: `oci://` downloads still ignore `-R`; no finding names it.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: a7d915f7 9967b9b6 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51569928160 passed
