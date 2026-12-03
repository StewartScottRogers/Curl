---
id: BL-6285
title: Run the harness's <client><tool> cli program for case 2330 and the <precheck> perl line for case 3500
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitLibrary/UpstreamCaseRunner.cs, Curl.Conformance.UnitLibrary/UpstreamPerlCheckLine.cs, Curl.Conformance.UnitLibrary/UpstreamTest3500Script.cs, Curl.Conformance.UnitLibrary/UpstreamSshFront.cs, Curl.Conformance.UnitLibrary/UpstreamSshServer.cs, Curl.Conformance.UnitLibrary/UpstreamTestDirectoryComposition.cs, Curl.Conformance.UnitLibrary/UpstreamPlatformFeatureTable.cs, Curl.Conformance.UnitLibrary/UpstreamSshLibraryFeatures.cs, Curl.Conformance.SshServer.UnitLibrary/UpstreamSshServerFactory.cs, Curl.Conformance.LibTest.UnitLibrary/CliEvDownload.cs, Curl.Conformance.LibTest.UnitLibrary/CliEvDownloadArguments.cs, Curl.Conformance.LibTest.UnitLibrary/CliEvDownloadRun.cs, Curl.Conformance.LibTest.UnitLibrary/LibTestPrograms.cs, Curl.Ssh.UnitLibrary/HostKeys/KnownHostsFile.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6285 — Run the harness's <client><tool> cli program for case 2330 and the <precheck> perl line for case 3500

## Goal

Upstream cases test2330, test3500 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the harness does not act on <client><tool> cli_ev_download (2330) and does not interpret the <client><precheck> line perl .../libtest/test3500.pl (3500).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2330: test2330 is skipped: the harness does not act on <client><tool>
  - test3500: test3500 is skipped: the harness does not interpret the <client><precheck> line perl Z:/repos/Curl.lanes/lane-4/Curl.Conformance.UnitTests/bin/Debug/net10.0/CurlTestCases/Original/libtest/test3500.pl test3500-186415449e87497da52b6...
- curl 8.23.0 source to compare: tests/data/test2330, tests/data/test3500, tests/libtest/cli_ev_download.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test2330 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3500 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Feasibility (2026-12-03): neither case is in upstream's `tests/data/DISABLED`; the reference curl 8.23.0 (Windows, Schannel) lists `ftp`, `sftp` and libssh2/1.11.1, so both can run. `tests/libtest` is not in the local gap data, so `cli_ev_download.c`, `test3500.pl` and `first.c` of tag curl-8_23_0 were read from upstream's repository.

- test2330: `CliEvDownload` (`cli_ev_download.c`: `-n -C -t -m` as `first.c`'s `cgetopt` reads them, serial `FORBID_REUSE` transfers driven by `curl_multi_socket_action`, `[t-N]` and `[ev]` stderr lines) with `CliEvDownloadArguments` and `CliEvDownloadRun`, one line in `LibTestPrograms.Ported`; `UpstreamCaseScreening.LibTestProgramName` now also names a `cli_<words>` tool. `curl_global_trace("ids,time")` is left out. The case ends with exit 28 as the reference does.
- test3500 needed four things: `UpstreamTest3500Script` (`test3500.pl`; its output and exit codes checked against the reference PortableGit's real Perl for the usage, missing file, empty key and success cases), `%SRCDIR/libtest/test3500.pl` rewritten to `./libtest/...` like test610/613, the `libssh2` feature (`UpstreamSshLibraryFeatures`) and `%LOGDIR/server/curl_host_key.pub` (`UpstreamSshServer.HostPublicKeyFile`, set by the factory), written before the precheck runs (`PrepareLogDirectory` moved ahead of it; only the SSH front overrides it).
- The case then exposed a product gap: Curl narrowed the host-key list by the first hashed entry whatever host it hashed (curl 8.21.0), so test3500's unrelated `ssh-ed25519` entry made the WinCNG-like preset fail with exit 79. curl 8.23.0 asks `libssh2_knownhost_checkp` whether the host has the hashed entry's key; `KnownHostsFile.FindNarrowingEntry` now does the same (`HostHasKeyOf`). ADR-1538 (Decided by Claude under Stewart's delegation). Focused unit tests in `Curl.Ssh.UnitTests` (`KnownHostsFileTests`), which replace the test that pinned the 8.21.0 behaviour.
- Manual runner (`CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"`): 2330 passed, 3500 passed; both appended to `PassingUpstreamCases.txt`.
- `dotnet build Curl.slnx -warnaserror`: 0 warnings, 0 errors. Fast tests: Curl.Conformance.UnitTests 4499 passed / 95 skipped / 0 failed (ratchet included), Curl.Conformance.LibTest.UnitTests 1431, Curl.Conformance.SshServer.UnitTests 139, Curl.Ssh.UnitTests 1032, Curl.Original.Protocol.Ssh.UnitTests 969, all green.
- Quality: `Measure-CodeQuality.ps1 -Library <3 libraries> -SkipTestRun -ResultsDirectory <dir>` over coverage from the libraries' own test projects (Curl.Conformance.UnitTests, .LibTest.UnitTests, .SshServer.UnitTests; not the whole solution): Curl.Conformance.UnitLibrary 100/100 line/branch, 0 failing members, Curl.Conformance.LibTest.UnitLibrary 100/100, 0 failing, Curl.Conformance.SshServer.UnitLibrary 100/100, 0 failing; worst CRAP 10. The first run found complexity 12 to 16 in seven new or touched members, which were split (`UpstreamPerlCheckLine` now dispatches through a one-line-per-script table). Curl.Ssh.UnitLibrary measured from its own test project alone lists 53 members that only other projects (Curl.Original.Protocol.Ssh.UnitTests) cover, none of them in `KnownHostsFile`; the changed members (`FindNarrowingEntry`, `HostHasKeyOf`, `EntriesNaming`) are not among the failures.
- `--ai-help`: no command-line option was added or changed.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 1b16a4ba f4df14bf 3e765149.
- 2026-12-03: Claimed, implemented and finished by a lane: cases 2330 and 3500 pass.
- 2026-12-03: Doing -> Done. Cases 2330 and 3500 pass; criteria checked and measured, see Notes.
