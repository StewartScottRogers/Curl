---
id: BL-6162
title: After a skipped --etag-save transfer of a glob URL, curl also fails a transfer with no URL (exit 3); Curl does not
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6144]
touches: [Curl.Console/CurlCommandRunner.UrlGlobbing.cs, Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/CurlCommandRunner.BinaryStandardOutput.cs, Curl.Console/UrlTransfer.cs, Curl.Console/CLAUDE.md, Curl.Cli.UnitLibrary/LibcurlSetupFailure.cs, Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagSkippedTransferTests.cs, Curl.Cli.UnitTests/LibcurlSourceCodeNoOptionSetTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6162 — After a skipped --etag-save transfer of a glob URL, curl also fails a transfer with no URL (exit 3); Curl does not

## Goal

After skipping a transfer of a URL that globs to several URLs, with a group after `--next`, Curl gives the same
requests, stdout, stderr, exit code and `--libcurl` bytes as curl 8.22.0.

## Context

Measured by BL-6144 (2026-11-29) with Git for Windows' `ucrt64` curl 8.22.0 and `Record-CurlExchange.ps1`:
`--libcurl lc.c -sS --etag-save nodir/x -H 'X-G: 1' -w '1[%{url}]\n' 'U/{a,a2}' --next -sS -H 'X-G: 2'
-w '2[%{url} %{urlnum} %{xfer_id}]\n' U/b U/c` requests `/{a,a2}` as written with `X-G: 2`, prints
`2[U/{a,a2} 0 0]`, then prints `curl: (3) URL using bad/illegal format or missing URL` and `2[ 0 0]`, writes two
`curl_easy_perform` lines and exits 3. Curl (ADR-1509) makes the first transfer only and exits 0. The cause in
`src/tool_operate.c`: the glob's URL count outlives the skip, so `create_single` adds a second `per_transfer`
before `select_next_url` finds no URL for it.

## Acceptance criteria

- [x] The repro gives the same requests, stdout, stderr, exit code and `--libcurl` bytes as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] ADR-1509's "Not copied yet" section states what is true afterwards.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Model, from curl 8.22.0's `src/tool_operate.c` (`create_single`, `select_next_url`,
  `serial_transfers`) and measured on Windows: after the transfer that took the skipped URL, that
  group and every later one get one transfer with no URL (not just one extra), and the run exits 3.
  Recorded in ADR-1509.
- Compared byte for byte with `ucrt64` curl 8.22.0 on 2026-11-29: stdout, stderr, requests, exit code
  and (where written) the whole `--libcurl` file are identical for the repro and for five variants
  (`-o` and progress meter; `-s`; a URL skipped twice; later groups with `--fail-early`, `-D`,
  `--etag-compare` and a second skip; `--fail-early` ending the taking transfer).
- Touches widened (no other task in Doing names the added files): the `--libcurl` source needed a
  "perform with no option" entry in `Curl.Cli.UnitLibrary`, and the taking transfer's `-w` line feeds
  on Windows needed `CurlCommandRunner.BinaryStandardOutput.cs`.
- No `--ai-help` change: no option added or changed.
- Quality run (`Curl.Cli.UnitLibrary`, `Curl.Console`): 100% line and branch. It found
  `TransferEachUrlAsync` at complexity 12; the two added branches were moved into
  `UploadsPairedWithUrl` and `EndGroupUrlsAsync`, which restores its previous branches. Not rerun.
- One `Curl.Console.UnitTests` run after that refactor had one failure,
  `RunAsync_ThreeUrlsToOneOrigin_...` (HTTP/2 multiplexing, 1 minute); it passed alone and in the
  full fast run. Filed as BL-6166.
- Filed for what is not copied: BL-6167 (`-D` file of such a group) and BL-6168 (`-Z`).

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 2743576a 6062d7e5 584a4d46 3d836d5e.
- 2026-11-29: Doing -> Done. Without -Z, a skipped --etag-save glob URL now also fails the transfers with no URL curl 8.22.0 makes (exit 3), byte for byte; -Z is BL-6168, the -D file BL-6167.
