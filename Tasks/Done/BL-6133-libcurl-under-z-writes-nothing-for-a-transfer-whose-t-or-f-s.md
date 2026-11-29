---
id: BL-6133
title: --libcurl under -Z writes nothing for a transfer whose -T or -F setup fails; curl writes its option lines
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerLibcurlTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6133 — --libcurl under -Z writes nothing for a transfer whose -T or -F setup fails; curl writes its option lines

## Goal

Under `-Z`, the `--libcurl` source after a `-T` or `-F` setup failure is byte-identical to curl 8.22.0's.

## Context

Found by BL-6116, which fixed the serial cases (`LibcurlTransfer.SetupFailure`). Measured 2026-11-28 with
Git for Windows curl 8.22.0: `curl -sS --libcurl lc.c -Z -T nofile http://127.0.0.1:1/a` writes 951 bytes
(all option lines, no `curl_easy_perform`) and `-Z -F f=@nofile` 721 bytes (lines up to the mime calls);
Curl writes 489 bytes for both: the first parallel batch is abandoned before the transfer is recorded
(`HoldInFirstBatch` / `ReportSkippedAsync` in `CurlCommandRunner`).
Also check, seen in the same run: `--etag-save nodir/x http://127.0.0.1:1/a --next -sS http://127.0.0.1:1/b`
under real curl exits 7 with a source naming URL `/a`; Curl's names `/b`. Measure which URL curl performs.

## Acceptance criteria

- [x] Both `-Z` repros write the same bytes as curl.
- [x] The `--etag-save` then `--next` case is measured and either matches curl or is filed as its own task.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 with `/ucrt64/bin/curl.exe` 8.22.0 (`/mingw64/bin` holds 8.21.0): in a `-Z` first batch
  that a setup failure abandons, curl has written the option lines of every transfer it set up, in order, with no
  `curl_easy_perform` (it writes none under `-Z`); the failing one stops where the serial case stops.
- Fix: `ReportAbandonedInFirstBatchAsync` now notes each abandoned transfer
  (`RecordAbandonedLibcurlTransferAsync`), with its `-T` size. No `Curl.Cli` change was needed. No ADR: it only
  matches curl.
- Byte-identical to curl afterwards: `-T`, `-F`, several transfers, `--next`, `--parallel-max 1` with the extra
  transfer failing, `-T .`, a `-T` URL ending in `/`, and a bad glob after a good URL.
- `--etag-save` then `--next`: curl performs and names `/a` (with the second group's `-w`); Curl performs `/b`.
  Filed as BL-6140. Also filed: BL-6141 (`-Z` `-D` failure exit code), BL-6142 (fatal telnet/rtsp batch, left
  noting nothing here because it is reported out of set-up order), BL-6143 (`--etag-compare` header missing).
- Seen, not filed: curl 8.22.0 loops, printing errors without end, on
  `-Z --parallel-max 1 U/1 U/2 --next -sS -F f=@nofile U/3` (55 MB of stderr before it was stopped); that is
  curl's defect and nothing to copy.
- Gates: build clean, fast tests green (59421 passed), `dotnet format` clean on the changed files,
  `Measure-CodeQuality.ps1 -Library Curl.Console` 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ef542fc5 af0a4191 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. under -Z, --libcurl writes the option lines of an abandoned first batch byte for byte as curl 8.22.0
