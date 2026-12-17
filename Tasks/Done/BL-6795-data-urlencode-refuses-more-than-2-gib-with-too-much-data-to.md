---
id: BL-6795
title: --data-urlencode refuses more than 2 GiB with "too much data to URL encode" and exit 2, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/DiskDataFileReader.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6795 — --data-urlencode refuses more than 2 GiB with "too much data to URL encode" and exit 2, as curl 8.24.0

## Goal

`curl --data-urlencode "x@<file over 2 GiB>"` exits 2 with `curl: too much data to URL encode`, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `tool: reject more than 2 GB of data to URL encode [133]`: `tool_getparam.c` reads the file with `file2memory` (limit 16 GiB), then `if(size > INT_MAX) { errorf("too much data to URL encode"); return PARAM_BAD_USE; }`. Measured 2026-12-16 with a 2147483649-byte file: curl 8.24.0 (Git for Windows 2.98.0-rc2 ucrt64) prints `curl: too much data to URL encode`, `curl: option --data-urlencode: is badly used here`, `curl: try ...` and exits 2, with and without a name (`x@file`, `@file`). Curl prints `curl: Failed to open <file>` then `option --data-urlencode: error encountered when reading a file` (exit 26) because `File.ReadAllBytes` throws above 2 GiB, which `DiskDataFileReader` reports as unreadable. A file up to int.MaxValue bytes behaves as now. See `CommandLineOptionTable.AppendUrlEncodedPostData` and `UrlEncodeValue`.

## Acceptance criteria

- [x] `--data-urlencode name@file` and `--data-urlencode @file` with a file longer than 2147483647 bytes exit 2 with the three lines above.
- [x] A unit test in Curl.Cli.UnitTests pins it with a stand-in `IDataFileReader` that reports the length without allocating it.
- [x] `--ai-help` is unchanged (no option change).
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Measured from Curl.Cli.UnitTests only: Curl.Cli.UnitLibrary has 3 members short of coverage that this change did not touch (CommandLineProtocolSet.SchemeLibcurlNames, CommandLineOptionTable lambda at line 327, CurlAiHelpText.IsExtensionsSubject); other test projects cover them. No member this change added or changed is outside a gate. Added IDataFileReader.IsLongerThanIntMaxValue (default false) with a DiskDataFileReader length seam, and CommandLineRefusal.TooMuchDataToUrlEncode. Standard input (@-) is not length-checked: the 2 GiB array limit already fails it as unreadable, as before. --url-query shares the same value encoder so it refuses likewise (curl uses the same path). No upstream ratchet case covers this.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 8daaa872 0f49b4b9 431cebe7 5f6ca825.
- 2026-12-16: Doing -> Done. Implemented; unit tests green
