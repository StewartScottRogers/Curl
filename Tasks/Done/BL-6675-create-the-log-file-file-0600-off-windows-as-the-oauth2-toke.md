---
id: BL-6675
title: Create the --log-file file 0600 off Windows, as the OAuth2 token cache is (EXT-192 follow-up)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/RunDiagnosticLog.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessExt192LogFileModeTests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6675 — Create the --log-file file 0600 off Windows, as the OAuth2 token cache is (EXT-192 follow-up)

## Goal

On Linux and macOS, `--log-file` creates its file with mode 0600, so the request lines it writes (URLs with query values, header names) cannot be read by other local users.

## Context

Follow-up to BL-6664 (fitness finding EXT-192, review 2026-12-10T1200). The finding observed: "on Linux the log file is mode 0644". BL-6664 fixed the header and URL redaction but left the file mode, which its acceptance check did not cover. ADR-1034 creates the OAuth2 token cache 0600 and ADR-1594 (BL-6665) creates `--cache-dir` entries 0600 and the folder 0700; follow the same pattern (`UnixCreateMode`, with a constructor seam so Windows lanes still cover the Unix branch). Start in `Hosts/Curl/Curl.Console/RunDiagnosticLog.cs`; the file may be opened elsewhere (`CurlCommandRunner.DiagnosticLog.cs`).

## Acceptance criteria

- [x] With umask 022 on Linux, `curl --log-level verbose --log-file d.log http://127.0.0.1:<p>/` leaves `d.log` at mode 600 (`stat -c %a d.log`); Windows behaviour is unchanged.
- [x] A focused unit test in `Hosts/Curl/Curl.Console.UnitTests/FitnessExt192LogFileModeTests.cs` pins the mode, the Unix check excluded on Windows with `[OSCondition]`, and the seam keeps 100% coverage on Windows.
- [x] The ADR that governs `--log-file` (or ADR-1595) records the mode.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: RunDiagnosticLog opened --log-file with the -o create mode (0666 before umask, so 0644). Fix: RunDiagnosticLog.LogFileCreateMode = 0600, passed to OpenForWriteAsync; Windows ignores it. Test: FitnessExt192LogFileModeTests (seam mode on all platforms, on-disk 0600 off Windows). ADR-1595 decision 4 records it.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 3d7a80f4 f7a6dbbd 610ddb6c efc6e1b7.
- 2026-12-10: Doing -> Done. log file created 0600 off Windows
