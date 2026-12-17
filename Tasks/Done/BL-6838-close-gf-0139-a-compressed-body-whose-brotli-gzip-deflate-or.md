---
id: BL-6838
title: Close GF-0139: A --compressed body whose brotli, gzip, deflate or zstd stream ends early exits 0 instead of 61
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6838 — Close GF-0139: A --compressed body whose brotli, gzip, deflate or zstd stream ends early exits 0 instead of 61

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0139 (A --compressed body whose brotli, gzip, deflate or zstd stream ends early exits 0 instead of 61), so a later gap analysis measures each of `behaviour:test4271`, `behaviour:test4272`, `behaviour:test4273` as `match`.

## Context

- Finding: GF-0139, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test4271`, `behaviour:test4272`, `behaviour:test4273`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test4271 (br) and test4273 (deflate): expected 'reference curl exits 61; stdout 0 bytes: ', actual '<verify><errorcode>: expected exit code 61, got 0'. test4272 (gzip, then zstd): expected 'upstream test4272 passes', actual '<verify><stdout> differs at byte 0 (line 1): expected "61\r\n", got "0\r\n"'. The recorded reference stderr says 'curl: (61) Brotli stream ended before completion' and 'curl: (61) Deflate stream ended before completion'; probed by hand, gzip says 'Gzip stream ended before completion' and zstd 'Zstd stream ended before completion' after writing the decoded 'hello'. Curl prints no error for any of the four. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 4271

Suggestion, copied from the finding:

In Curl.Original.Protocol.Http.UnitLibrary, make HttpContentCodingDecoder (and HttpContentDecoder, which drives it) fail with exit 61 (BadContentEncoding) when the body ends after some encoded bytes arrived but before the coding's stream finished. Its doc comment states the old rule ('A body that ends before its coding's stream does is not an error'); replace it. Write what was decoded first, then use curl 8.24.0's texts from lib/content_encoding.c: 'Deflate stream ended before completion', 'Gzip stream ended before completion', 'Brotli stream ended before completion', 'Zstd stream ended before completion'. An empty body must stay exit 0. Exit 61 then makes --remove-on-error delete the -o file, as the cases' <notexists> expects. Release notes 8.24.0: 'content encoding: reject incomplete zlib streams', and the same for brotli and zstd.

## Acceptance criteria

- [x] `behaviour:test4271`: Curl answers what curl 8.24.0 answers, `reference curl exits 61; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test4272`: Curl answers what curl 8.24.0 answers, `upstream test4272 passes`, so the item measures `match`.
- [x] `behaviour:test4273`: Curl answers what curl 8.24.0 answers, `reference curl exits 61; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- Probed curl 8.24.0 content_encoding.c: gzip/deflate fail at end of body when the zlib writer started (any byte arrived) and the stream did not end; brotli when the decoder consumed input; zstd when the last decompress call returned nonzero. Implemented as HttpContentCodingDecoder.Finish (called by HttpContentDecoder.Finish from HttpResponseBodyReader.CopyAsync after the body is copied, so decoded bytes are written first). Empty body stays exit 0. test4271-4273 added to the ratchet.
- No option added or changed, so --ai-help is unchanged.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 4150e82b 4c90de67 d14a5886 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. A --compressed body that ends before its brotli, gzip, deflate or zstd stream finishes is exit 61 as curl 8.24.0; cases 4271-4273 pass
