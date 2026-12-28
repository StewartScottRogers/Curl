---
id: BL-7554
title: Keep a Location of file://c| from ending the run on Windows
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7554 — Keep a Location of file://c| from ending the run on Windows

## Goal

On Windows no `Location` value a server sends can end the run, and a drive written with `|` is read as the URL parser reads it.

## Context

Found by the shift-end review (ADR-0710) of 832c1f30ea...3edc6eb562 on 2026-12-28 by two reviewers, and measured by the coordinating session on Windows: two URLs, the first answered `200` with `Location: file://c|`. curl 8.24.0 writes both bodies, `%{redirect_url}` is `file://c|`, exit 0. Curl writes nothing, ends with `curl: (2) startIndex ('-1') must be a non-negative value.` and does not fetch the second URL. `-L` is not needed.

`HttpRedirectLocation.WithoutFileHost` (30f5205555, BL-7500) slices at `IndexOf('/')` without looking for -1. `StartsWithDrive` there takes only `:`, `CurlUrlParser.StartsWithDriveLetter` also `|`, with a slash, a backslash or the end after it. So `file://c|/x` loses its drive too.

## Acceptance criteria

- [x] `file://c|`, `file://c|\x`, `file://c|/x`, `file://c:`, `file://c:\x` and `file://host` in a `Location`, with and without `-L` and `-Z`, give curl 8.24.0's output and exit code on Windows and Linux, measured.
- [x] A table of odd `Location` values with every scheme form shows that `Find` throws for none of them, with drive letters on and off.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Pushed as b1e91f100e (pull request 527 for master). Measured against curl 8.24.0 with `file://c|`, `file://c|\x`, `file://c|/x`, `file://c:`, `file://c:\x`, `file://host`, `file:///c|/x` and `file:///c:x`, each with `200`, `200 -L`, `200 -Z` and `302 -L`: 32 cases on Windows (`Record-CurlExchange.ps1`) and 32 on Linux (`curlimages/curl:8.24.0`), no difference in output, request bytes or exit code. Tests: `HttpRedirectLocationDriveLetterTests`.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c8639d06 fe7c80ea 40307d67 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52369837824 passed
