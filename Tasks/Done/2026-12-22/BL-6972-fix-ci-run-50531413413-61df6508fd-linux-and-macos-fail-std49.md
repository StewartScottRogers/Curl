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
completed: 2026-12-19
---
# BL-6972 — Fix CI run 50531413413 (61df6508fd): Linux and macOS fail Std493 VariableDirectoryOnWindows and two CurlCompositionLdapTests OpenLdap -v tests

## Goal

CI run 50531413413's failing tests pass on Windows, Linux and macOS, so `work/dark-factory` is green again.

## Context

CI run 50531413413 (head 61df6508fd, 2026-12-19 19:50Z) passed on Windows and failed Build and test on ubuntu-latest and macos-latest:

- `Curl.Cli.Std493DirectoryArgumentTests.Parse_VariableDirectoryOnWindows_IsRefusedWithThePermissionDeniedLine` (BL-6909, 7da4e0c12c): on Linux the Windows-branch test reads a real directory and the OS text differs; actual `curl: Failed to open /tmp/std493-...: Permission curl: deniedcurl: option --variable: ...`. A test of the Windows branch must not depend on the host OS's file behaviour: inject the reader's answer, or mark the test `[OSCondition(OperatingSystems.Windows)]` if it is about the real Windows file system.
- `Curl.Console.CurlCompositionLdapTests.CreateRunner_OpenLdapVerboseSearch_WritesTheMeasuredLinesAndTheEntry` (stderr not equal) and `CreateRunner_OpenLdapsVerboseSearch_ConnectsWithTls` (does not end with the expected suffix), on Linux and macOS. Likely cause: BL-6911 (1d3c009aef, ADR-1672) changed the OpenSSL build's TLS `-v` lines and order and did not run the Curl.Console tests. Read the CI log (`gh run view 50531413413 --log-failed`) for the exact difference, reach the OpenSSL build on Windows through the existing seams to reproduce, and decide by curl 8.24.0's measured bytes (ADR-1672) whether the test or the code is wrong.

## Acceptance criteria

- [x] Each failing test passes, and does not depend on the host OS where it pins one platform's answer; Notes name the cause of each.
- [x] `dotnet build` and the fast tests of Curl.Cli.UnitTests, Curl.Console.UnitTests, Curl.Networking.UnitTests and Curl.Tls.UnitTests pass on Windows.
- [x] The next CI push run on `work/dark-factory` passes on all three operating systems; Notes name it.

## Notes

Run 50531413413 failed four tests, not three: `gh run view --log-failed` also showed
`HttpProxyTunnelTests.ReadReplyAsync_WhenTheRefusalsBodyLeftBytesAndTheReadThenResets_WordsItByWhetherTheConnectIsResent`
("a first CONNECT") on Linux and macOS. All four were tests pinning the wrong thing; no production code changed (commit 497ec173ff).

- `CurlCompositionLdapTests.CreateRunner_OpenLdapVerboseSearch_WritesTheMeasuredLinesAndTheEntry` and
  `CreateRunner_OpenLdapsVerboseSearch_ConnectsWithTls`: not BL-6911. BL-6912 (24bf220580, STD-500) measured that curl
  8.24.0's OpenLDAP build ends a successful `-v` transfer with `* shutting down connection #0`, and changed
  `LdapProtocolHandler` and its own unit test, but these two Console tests run only off Windows and still expected
  `* Connection #0 to host ... left intact`. Curl is right; the tests now expect the measured line.
- `Std493DirectoryArgumentTests.Parse_VariableDirectoryOnWindows_IsRefusedWithThePermissionDeniedLine`: the injected
  Windows reader is already used (`DiskDataFileReader.ForPlatform(true)`), and the reason was right on Linux too. curl wraps
  the `Failed to open <file>: Permission denied` message at 79 columns, and the short `/tmp/std493-...` path put the break
  between `Permission` and `denied`, which `string.Concat` of the lines then split with `curl: `. The test now puts the
  wrapped message back together and pins it whole, so where the break falls no longer matters.
- `HttpProxyTunnelTests` (BL-6907, af79dbb090): the first-CONNECT row pinned Windows' `Recv failure: Connection was reset`;
  curl words the reset with the platform's `strerror` (`Connection reset by peer` on Linux and macOS), which the code gets
  from `CurlSocketErrorText`. The test now takes the expected text from `CurlSocketErrorText.ReceiveFailure`, as the test
  beside it does.

Windows: Curl.Cli.UnitTests 4675 passed / 29 skipped, Curl.Console.UnitTests 3824 / 42, Curl.Networking.UnitTests 5978 / 34,
Curl.Tls.UnitTests 1398 / 0, all built with `-warnaserror`. Measure-CodeQuality not run: only tests changed.

CI push run 50534299067 (head 497ec173ff) concluded success: Build and test passed on windows-latest, ubuntu-latest and
macos-latest, and the quality gates, guard hooks and audit self-tests passed too.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 43fa6c20 de163ae2 bee915e7.
- 2026-12-19: Doing -> Done. The four Linux and macOS tests pin curl 8.24.0's bytes host-independently; CI run 50534299067 green on all three OSes
