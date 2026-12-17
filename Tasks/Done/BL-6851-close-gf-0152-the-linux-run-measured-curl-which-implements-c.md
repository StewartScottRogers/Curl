---
id: BL-6851
title: Close GF-0152: On Linux, behaviour:test315 (a compressed HTTP GET) differs from curl 8.24.0 in stderr (on linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-16
completed: 2026-12-17
---
# BL-6851 — Close GF-0152: On Linux, behaviour:test315 (a compressed HTTP GET) differs from curl 8.24.0 in stderr (on linux)

## Goal

Curl behaves as curl 8.24.0 does on linux for `behaviour:test315`, the one item still open in gap finding GF-0152, so a later gap analysis measures it `match`.

## Context

- Finding: GF-0152, filed by the gap analysis office (ADR-0433). It was filed from a stale 8.23.0 Linux measurement; the 8.24.0 re-measure of run 2026-12-16_1923 matches 785 of its 786 items, and `behaviour:test82` (removed upstream in 8.24.0) went to GF-0153, closed. The finding now lists only `behaviour:test315`.
- Area: behaviour. Platform: linux, measured against curl 8.24.0 built with OpenSSL by the gap-platforms workflow (.github/workflows/gap-platforms.yml, ADR-0505). Windows excludes test315, so only Linux shows the gap.
- Measured difference: expected `reference curl exits 61; stdout 0 bytes: `, actual `stderr differs` (the exit code and stdout agree; only the stderr text differs), keywords HTTP, HTTP GET, compressed.
- Lanes test only on Windows, so a lane cannot see this gap pass locally. The proof is the gap-platforms workflow (`gh workflow run gap-platforms.yml -f ref=<branch>`) or the CI job on linux passing a test that pins the case; write it platform-neutral or mark it for Linux.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json). Yardstick: `tests/data/test315` in the curl 8.24.0 release tarball.
- Touches: none. The gap closes only when a later gap analysis re-measures the item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Notes

Earlier text of this task listed 786 items under the title "The Linux run measured Curl ... against curl 8.23.0's cases"; that was an artefact of a stale measurement and is superseded by the above.

- 2026-12-17: Fixed (commit 3007654297). Measured with the Windows 8.24.0 reference (Schannel, brotli/1.2.1) through Record-CurlExchange.ps1: a non-chunked corrupt Brotli body (test315's bytes, and FFFFFFFF) exits 61 with `Brotli stream ended before completion`; the same bodies chunked exit 61 with `Failed reading the chunked-encoded stream`; a corrupt Zstandard body keeps `Unrecognized or bad HTTP Content or Transfer-Encoding`. HttpContentCodingDecoder.DecodeBrotli now throws the Brotli text for InvalidData, and HttpResponseBodyReader.WriteChunkDataAsync rewrites it to the chunked text. Pinned by HttpContentCodingDecoderTests (two br rows) and the existing chunked "corrupt br" case. Classed as curl's choice (ADR-1611 class 2: wording), matched, not recorded as an upstream defect. test315 was already in the ratchet (in-process harness checks no stderr), so PassingUpstreamCases.txt is unchanged. Closes on the next linux run.

Linux behaviour 1921 of 1933 (run 2026-12-17_1320): gap 1 (test315, above) and 11 `unmeasured` (all `harness-unsupported`, Gap/ tooling artefacts, not Curl defects, for the coordinator to mark excluded): libtest programs not ported (test1923, test1925, test1990, test2120, test2313); `<verify><postcheck>` not interpreted (test1792, test3041, test3042); Perl progress-meter strip rule not run (test3039, test3040); a Perl command not run (test3772). reference-diverges, build artefacts counted as match: test590, test1817. Windows excludes test315 under ADR-1622, whose reason (reference without brotli) no longer holds; that is a Gap/ exclusion for the coordinator to drop.

## Acceptance criteria

- [x] `behaviour:test315`: Curl's stderr equals curl 8.24.0's on linux (both exit 61, stdout empty), so the item measures `match`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the stderr text (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Log

- 2026-12-17: Backlog -> Doing. Criteria at claim: 6ceecb6e 3ddcf612 3d836d5e.
- 2026-12-17: Doing -> Done. Fixed in 3007654297; GF-0152 closes on the next linux run
