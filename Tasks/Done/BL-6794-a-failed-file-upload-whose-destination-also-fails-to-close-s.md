---
id: BL-6794
title: A failed file:// upload whose destination also fails to close still ends with a curl exit code
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6794 — A failed file:// upload whose destination also fails to close still ends with a curl exit code

## Goal

When a file:// upload fails part-way and closing its destination also throws an IOException, the transfer ends with the upload failure's curl exit code instead of letting the exception escape the handler.

## Context

Left as a risk by BL-6768: `FileProtocolHandler.UploadThenCloseAsync` calls a synchronous `destination.Dispose()` in its `catch (Exception)` path, and an IOException from that Dispose (a flush of buffered bytes failing) replaces the original exception and escapes the handler, so the tool crashes instead of ending with a curl exit code. Use the existing `CloseAsync` (which turns the failure into a value) there and keep the original failure.

## Acceptance criteria

- [x] A focused unit test in `Curl.Original.Protocol.File.UnitTests` pins an upload whose write fails and whose destination close also throws IOException: the handler returns a result with a curl exit code and throws nothing.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: ad0df5f5 30365076.
- 2026-12-16: Doing -> Done. UploadThenCloseAsync closes through CloseAsync on failure, so a failing close never replaces the original exception
