---
id: BL-7490
title: Fix fitness finding EXT-329: a CoAP server that repeats block 0 makes the download loop
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Blockwise/CoapBlockwiseTransfer.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7490 — Fix fitness finding EXT-329: a CoAP server that repeats block 0 makes the download loop

## Goal

EXT-329 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-329 [Low] (new): A CoAP server that answers block 0 again and again makes the download loop with no error

- Confidence: Confirmed (mock, Windows, twice)
- Protocol/area: coap block-wise GET
- Repro: UDP mock answering every request (any Block2 number) with 2.05, Block2 num=0 M=1 SZX=0 and 16 bytes. `curl -sS -m 5 coap://127.0.0.1:P/x`
- Expected: exit 56 at once, as for a short or skipped block (`CoAP server sent block 2 out of order or short`).
- Actual: 45,013 requests in 5 s, nothing written, exit 28; without -m it does not end.
- Likely location: CoapBlockwiseTransfer: a lower block number is treated as something to ask again, with no limit.
- Acceptance check: exit 56 without -m.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-329's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Lane 2: one repeated block is still asked past (the existing behaviour and test); the second in a row is exit 56. Repro run against a UDP mock: exit 56 after 3 requests, without -m.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: b5fe8319 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
