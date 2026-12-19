---
id: BL-6972
title: Fix CI run 50531413413 (61df6508fd): Linux and macOS fail Std493 VariableDirectoryOnWindows and two CurlCompositionLdapTests OpenLdap -v tests
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitTests/Std493DirectoryArgumentTests.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionLdapTests.cs]
requirement: none
created: 2026-12-19
completed:
---
# BL-6972 — Fix CI run 50531413413 (61df6508fd): Linux and macOS fail Std493 VariableDirectoryOnWindows and two CurlCompositionLdapTests OpenLdap -v tests

## Goal

CI run 50531413413's failing tests pass on Windows, Linux and macOS, so `work/dark-factory` is green again.

## Context

CI run 50531413413 (head 61df6508fd, 2026-12-19 19:50Z) passed on Windows and failed Build and test on ubuntu-latest and macos-latest:

- `Curl.Cli.Std493DirectoryArgumentTests.Parse_VariableDirectoryOnWindows_IsRefusedWithThePermissionDeniedLine` (BL-6909, 7da4e0c12c): on Linux the Windows-branch test reads a real directory and the OS text differs; actual `curl: Failed to open /tmp/std493-...: Permission curl: deniedcurl: option --variable: ...`. A test of the Windows branch must not depend on the host OS's file behaviour: inject the reader's answer, or mark the test `[OSCondition(OperatingSystems.Windows)]` if it is about the real Windows file system.
- `Curl.Console.CurlCompositionLdapTests.CreateRunner_OpenLdapVerboseSearch_WritesTheMeasuredLinesAndTheEntry` (stderr not equal) and `CreateRunner_OpenLdapsVerboseSearch_ConnectsWithTls` (does not end with the expected suffix), on Linux and macOS. Likely cause: BL-6911 (1d3c009aef, ADR-1672) changed the OpenSSL build's TLS `-v` lines and order and did not run the Curl.Console tests. Read the CI log (`gh run view 50531413413 --log-failed`) for the exact difference, reach the OpenSSL build on Windows through the existing seams to reproduce, and decide by curl 8.24.0's measured bytes (ADR-1672) whether the test or the code is wrong.

## Acceptance criteria

- [ ] Each failing test passes, and does not depend on the host OS where it pins one platform's answer; Notes name the cause of each.
- [ ] `dotnet build` and the fast tests of Curl.Cli.UnitTests, Curl.Console.UnitTests, Curl.Networking.UnitTests and Curl.Tls.UnitTests pass on Windows.
- [ ] The next CI push run on `work/dark-factory` passes on all three operating systems; Notes name it.

## Notes

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 43fa6c20 de163ae2 bee915e7.
