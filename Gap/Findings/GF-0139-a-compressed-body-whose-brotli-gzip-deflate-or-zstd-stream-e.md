---
id: GF-0139
title: A --compressed body whose brotli, gzip, deflate or zstd stream ends early exits 0 instead of 61
area: behaviour
platform: windows
key: behaviour:compressed-body-ended-before-completion-accepted
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test4271, behaviour:test4272, behaviour:test4273]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests]
task: BL-6838
tasks: [BL-6838]
---
# GF-0139 - A --compressed body whose brotli, gzip, deflate or zstd stream ends early exits 0 instead of 61

## Summary

Curl differs from upstream curl in behaviour: A --compressed body whose brotli, gzip, deflate or zstd stream ends early exits 0 instead of 61.

## Evidence

test4271 (br) and test4273 (deflate): expected 'reference curl exits 61; stdout 0 bytes: ', actual '<verify><errorcode>: expected exit code 61, got 0'. test4272 (gzip, then zstd): expected 'upstream test4272 passes', actual '<verify><stdout> differs at byte 0 (line 1): expected "61\r\n", got "0\r\n"'. The recorded reference stderr says 'curl: (61) Brotli stream ended before completion' and 'curl: (61) Deflate stream ended before completion'; probed by hand, gzip says 'Gzip stream ended before completion' and zstd 'Zstd stream ended before completion' after writing the decoded 'hello'. Curl prints no error for any of the four. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 4271

## Suggestion

In Curl.Original.Protocol.Http.UnitLibrary, make HttpContentCodingDecoder (and HttpContentDecoder, which drives it) fail with exit 61 (BadContentEncoding) when the body ends after some encoded bytes arrived but before the coding's stream finished. Its doc comment states the old rule ('A body that ends before its coding's stream does is not an error'); replace it. Write what was decoded first, then use curl 8.24.0's texts from lib/content_encoding.c: 'Deflate stream ended before completion', 'Gzip stream ended before completion', 'Brotli stream ended before completion', 'Zstd stream ended before completion'. An empty body must stay exit 0. Exit 61 then makes --remove-on-error delete the -o file, as the cases' <notexists> expects. Release notes 8.24.0: 'content encoding: reject incomplete zlib streams', and the same for brotli and zstd.

## Measurements

- 2026-12-16_1923: 3 of 3 items are gaps.
- 2026-12-17_1320: 0 of 3 items are gaps.
- 2026-12-18_1134: 0 of 3 items are gaps.
- 2026-12-18_2049: 0 of 3 items are gaps.
- 2026-12-28_2044: 0 of 3 items are gaps.
- 2026-12-31_0906: 0 of 3 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6838.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
