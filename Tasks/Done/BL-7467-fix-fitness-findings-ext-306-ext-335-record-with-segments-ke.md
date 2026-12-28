---
id: BL-7467
title: Fix fitness findings EXT-306, EXT-335: --record with --segments keeps one part and replays a quarter of the file
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary/ExchangeKey.cs, Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary, Extended/Features/SegmentedDownload/Curl.Extension.SegmentedDownload.UnitLibrary/SegmentedDownloadTransferHook.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7467 — Fix fitness findings EXT-306, EXT-335: --record with --segments keeps one part and replays a quarter of the file

## Goal

EXT-306, EXT-335 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-306 [High] (new): `--record` with `--segments` records one 206 part under the whole URL; `--replay` then writes a quarter of the file with exit 0, and recording itself fails at random

- Confidence: Confirmed
- Protocol/area: --record/--replay with --segments
- Repro: server: `GET /big` serves 20000 bytes with `ETag: "v1"`, honours `Range: bytes=a-b` with 206 and `Content-Range`. `curl -sS --segments 4 --record rr http://127.0.0.1:P/big -o o` (repeat in a fresh dir until it exits; about half the runs exit 23), then `curl -sS --replay rr http://127.0.0.1:P/big -o o2 -w '%{http_code} %{size_download}\n'` (with or without --segments 4).
- Expected: o2 is the 20000-byte file, or the replay fails; recording succeeds.
- Actual: `curl: (23) Failed writing the --record directory rr` in 3 of 5 runs (no output file, `.tmp` files left). Whether it exits 0 or 23, the directory holds a single exchange `GET .../big` whose answer is `206 Partial Content`, `Content-Range: bytes 10000-14999/20000` (one segment, whichever wrote last). Replay prints `206 5000`, exit 0: 5000 bytes, not even the first ones.
- Likely location: ExchangeKey.For (the per-segment `Range` request header is not part of the key) and the record store's concurrent writes; SegmentedDownloadTransferHook runs outside the record hook.
- Acceptance check: the record run exits 0 every time and replay writes 20000 identical bytes.

### EXT-335 [Low] (new): `--segments` reports the download as `206` and shows the first segment's headers

- Confidence: Confirmed
- Protocol/area: --segments
- Repro: same server. `curl -sS --segments 4 -i -w '%{http_code}' http://127.0.0.1:P/big`
- Expected: one whole-resource response (200, Content-Length 20000), as --checksum/--content-digest runs of the same command report `200`.
- Actual: `HTTP/1.1 206 Partial Content`, `Content-Range: bytes 0-4999/20000`, `Content-Length: 5000` above a 20000-byte body; `%{http_code}` 206. A script that checks for 200, or `-D` consumers, see a partial transfer.
- Likely location: SegmentedDownloadTransferHook.JoinAsync (writes segments[0]'s headers and report).
- Acceptance check: the command prints a 200 head with Content-Length 20000.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-306's acceptance check holds on the platforms it names.
- [x] EXT-335's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Recorded as one exchange: `--segments` now sits inside `--record`/`--replay` and before PrivacyPass and DPoP (ADR-2002).
The joined download reads as one `200` with the complete `Content-Length`. A recording that holds part of a response
fails the replay with exit 18; a truncated exchange file reads as no recording (exit 7). `-H "Range: ..."` is part of
the key, and two `-Z` transfers of one URL take turns moving the exchange into place. Checked end to end on Windows
with a loopback server (5 rounds of record and replay, `-i`/`-w`, `-r`, `-Z`, `--retry`, a cut recording); Linux is
covered by the unit tests on GitHub only.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f544b2cb 468d64a7 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
