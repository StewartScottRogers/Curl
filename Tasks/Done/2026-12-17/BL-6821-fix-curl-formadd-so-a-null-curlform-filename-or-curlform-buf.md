---
id: BL-6821
title: Fix curl_formadd so a NULL CURLFORM_FILENAME or CURLFORM_BUFFER answers NULL before OPTION_TWICE, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/FormAddCall.cs, Transfer/Engine/Curl.Engine.UnitTests/FormAddCallNullFileNameTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6821 — Fix curl_formadd so a NULL CURLFORM_FILENAME or CURLFORM_BUFFER answers NULL before OPTION_TWICE, as curl 8.24.0

## Goal

curl_formadd answers CURL_FORMADD_NULL for a NULL CURLFORM_FILENAME or CURLFORM_BUFFER even when one was already given, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes). `formdata: reject NULL filename and buffer name options [129]` (8e08ef0fad) checks the value first in `formadd`: `if(!avalue) retval = CURL_FORMADD_NULL; else if(showfilename) CURL_FORMADD_OPTION_TWICE`. The first NULL is already `Null` in Curl (`FormAddCall.ReadShowFileName`, `Transfer/Engine/Curl.Engine.UnitLibrary/FormAddCall.cs` line 245), but Curl tests the second-use case first, so a NULL name after a name was set answers `OptionTwice` where 8.24.0 answers `Null`. The sibling fix `formdata: reject file parts without a file in formadd_check [266]` is already in (`FormPost.Complete` answers `Incomplete` for a field with no value). Read from the code, not run.

## Acceptance criteria

- [x] A test in `Curl.Engine.UnitTests` (`FormAddCallNullFileNameTests.cs`) shows `CURLFORM_FILENAME` NULL and `CURLFORM_BUFFER` NULL answer `CurlFormAddCode.Null`, both as the first name and after a name was given.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

A very small task; it may be done together with another edit of `FormAddCall.cs`.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 1706580b b65a25f1.
- 2026-12-16: Lane 5: FormAddCall.ReadShowFileName checks the value for NULL before the second-use check, as 8.24.0 formadd; tests in FormAddCallNullFileNameTests (measured from Curl.Engine.UnitTests only).
- 2026-12-16: Doing -> Done. FormAddCall.ReadShowFileName answers Null before OptionTwice, as 8.24.0
