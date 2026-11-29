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
completed:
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

- [ ] Both `-Z` repros write the same bytes as curl.
- [ ] The `--etag-save` then `--next` case is measured and either matches curl or is filed as its own task.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ef542fc5 af0a4191 6062d7e5 3d836d5e.
