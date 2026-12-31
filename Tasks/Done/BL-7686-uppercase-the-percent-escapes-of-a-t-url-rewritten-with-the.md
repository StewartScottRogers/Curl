---
id: BL-7686
title: Uppercase the percent-escapes of a -T URL rewritten with the file name as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/UploadUrl.cs, CommandLine/Cli/Curl.Cli.UnitTests, Hosts/Curl/Curl.Console.UnitTests/Af0623UploadWriteOutUrlTests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7686 — Uppercase the percent-escapes of a -T URL rewritten with the file name as curl does

## Goal

A -T URL that has the file name appended sends and prints its percent-escapes with upper-case hex digits, as curl 8.24.0 does.

## Context

Found during BL-7685. Measured on Windows with curl 8.24.0: `-T up.txt http://127.0.0.1:<port>/%41%2f/` sends `PUT /%41%2F/up.txt` and prints `%2F` in %{url} and %{url_effective}. Curl prints `%2f` in both (its request bytes were not measured). Without -T, curl and Curl both keep `%2f`. Start at UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile.

## Acceptance criteria

- [x] A unit test shows that appending a file name to `http://h/%41%2f/` gives the path `/%41%2F/` plus the name, and that a URL naming a file keeps `%2f`, both as measured with curl 8.24.0.

## Notes

Fixed in 2a05e54dcf. Cause: UploadUrl copied the path as typed when it appended the name. Measured with curl 8.24.0: every %XX in the path is upper-cased (request line not re-measured here); userinfo and fragment are not. Tests: UploadUrlTests; Cli 4814 passed, gates 0 failing. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 749ea9b3.
- 2026-12-30: Doing -> Done. CI run 52914159195 passed
