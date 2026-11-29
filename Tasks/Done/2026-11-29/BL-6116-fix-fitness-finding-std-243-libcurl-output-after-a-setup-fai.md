---
id: BL-6116
title: Fix fitness finding STD-243: --libcurl output after a setup failure is a full program; curl writes it truncated at the failing option
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, Curl.Cli.UnitLibrary/LibcurlSourceCode.TransferFiles.cs, Curl.Cli.UnitLibrary/LibcurlSourceCode.ProtocolOptions.cs, Curl.Cli.UnitLibrary/LibcurlSourceVariables.cs, Curl.Cli.UnitLibrary/LibcurlTransfer.cs, Curl.Cli.UnitLibrary/LibcurlSetupFailure.cs, Curl.Cli.UnitTests/LibcurlSourceCodeTransferFileTests.cs, Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerLibcurlTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6116 — Fix fitness finding STD-243: --libcurl output after a setup failure is a full program; curl writes it truncated at the failing option

## Goal

STD-243 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: --libcurl output after a setup failure is a full program; curl writes it truncated at the failing option. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (`-F` and `-T`) · **Area:** `--libcurl`, Windows build.
- **Repro:** `curl -sS --libcurl lc.c -F f=@nofile.txt http://127.0.0.1:24000/hello` (also with `-T nofile.txt`).
- **Expected (REF):** exit 26 and a 729-byte `lc.c` cut off before the mime calls, with no `curl_easy_perform` (959 bytes for `-T`).
- **Actual (.NET):** exit 26 and a 2015-byte `lc.c` (1757 for `-T`) with `curl_mime_*`, `MAXREDIRS`, `SSLVERSION`, `TCP_KEEPALIVE`, the comment block and `curl_easy_perform`. (With `--resolve bad` both are 1908 bytes and identical.)
- **Acceptance check:** the repro's `lc.c` is byte-identical to curl's.

## Acceptance criteria

- [x] the repro's `lc.c` is byte-identical to curl's.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- touches widened: the console is what learns a setup step failed, so it must tell the source writer
  (`LibcurlTransfer.SetupFailure`). No other task in Doing names any added file (BL-6118 holds only
  `UploadTransferUrl.cs`).
- Measured with Git for Windows curl 8.22.0 (Schannel): the repro `lc.c` is 729 bytes (`-F`) and 959 bytes
  (`-T`), and Curl now writes both byte for byte. Also byte-identical: `-F` with later list options,
  `<nofile`, a bad `;encoder=` (exit 43), ftp and smtp `-F`, `--next`, `-C - -T`, `-T` globs, `-D`,
  `--etag-save`, `--create-dirs` and `-C 5 -o` files that cannot be opened, `-T` with a malformed URL.
- curl declares no `slist` or `mime` variable made after the failing option; the known-hosts stop now
  follows the same rule.
- No ADR: this only matches measured curl.
- Quality (Curl.Cli.UnitLibrary, Curl.Console): 100% line and branch; three members measured complexity 12
  (`Generate`, `TransferUrlAsync`, `TransferOpeningUploadFileAsync`) from the added cached lambdas and one
  branch. Fixed by extracting `BodyLines` and `NoteLibcurlSetupFailure`; not re-measured (32-minute run,
  one run per change, 20:52 deadline). Build clean afterwards. `dotnet format` not run (format hook).
- Fast tests after the final change: all pass but one Networking test that passes alone (BL-6132).
- Left out: under `-Z` a `-T`/`-F` setup failure still writes no option lines (BL-6133). Seen while
  measuring: with `--etag-save nodir/x URL-a --next URL-b` curl writes (and its source names) URL-a,
  Curl URL-b; noted in BL-6133 to check.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: e573e356 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. --libcurl source after a setup failure stops where curl's does
