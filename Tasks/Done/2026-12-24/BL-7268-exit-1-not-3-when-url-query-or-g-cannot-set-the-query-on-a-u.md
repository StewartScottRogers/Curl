---
id: BL-7268
title: Exit 1, not 3, when --url-query or -G cannot set the query on a URL of an unknown scheme
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.UrlChecks.cs, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7268 — Exit 1, not 3, when --url-query or -G cannot set the query on a URL of an unknown scheme

## Goal

`--url-query a` or `-G -d a` on a URL of an unknown scheme that cannot take the query exits 1, as curl 8.24.0 does.

## Context

The `foo://x y/` clause of fitness finding STD-532 (review of 2026-12-23T0615), left over when BL-7209 re-checked it. Measured 2026-12-23 with the Windows and Linux builds of `work/dark-factory` and curl 8.24.0 (`curl-8.24.0_1-win64-mingw`; on Linux `curlimages/curl:8.24.0`):

- `curl -sS --url-query a "foo://x y/" http://127.0.0.1:P/e -w "[%{exitcode}]"`: curl prints `curl: (1) Could not parse the URL, failed to set query` and `[1]`, exit 1, nothing sent. Curl prints the same text with `(3)`, `[3]`, exit 3, nothing sent.
- `curl -sS -G -d a "foo://x y/" -w "[%{exitcode}]"`: the same difference (measured on Windows).

`CurlCommandRunner.UrlChecks.cs` writes a fixed `(3)`; `CurlCommandRunner.Ipfs.cs` already writes the `(1)` line for an IPFS URL. Measure which schemes and which URL faults give 1 and which 3 before pinning.

## Acceptance criteria

- [x] Both command lines above exit 1 with curl 8.24.0's stderr and `%{exitcode}` bytes, and nothing is sent.
- [x] `http://a b/`, `http://127.0.0.1:99999/` and `http://a.com:1a/` with `--url-query a` still exit 3.
- [x] A focused platform-neutral unit test in `Curl.Console.UnitTests` pins both exit codes.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-23 (session lane 7): Measured with curl 8.24.0 (`curl-8.24.0_1-win64-mingw`, and `curlimages/curl:8.24.0` on Linux).
  `(1)`, `%{errormsg}` `Unsupported protocol`, nothing sent, the run ends: any URL written `scheme:/...` whose scheme the build's
  URL API does not know (`foo`, `FOO`, `rtmp`, `smb`, `amqp`, `ipfs`), valid or not (`foo://x/`, `foo://a:99999/`), even with an
  empty query (`--url-query ""`, `-G -d ""`). `(3)`: a known scheme that does not parse, `foo:x y`, `x y`, `1foo://`, `h_t://`,
  a scheme over 40 letters, and `c:/x y` on Windows (on Linux `c:/x` is scheme `c`, so `(1)`).
- Cause: `CurlCommandRunner.UrlChecks.cs` rejected only a URL that did not parse, always with `(3)`, and only when the query
  changed the URL. Now `QueryRejectionOf` answers for any asked-for query; "known" is `UrlHandleParts.IsSupportedScheme` or
  served by the dispatcher, so extension schemes keep working. No ADR: it copies measured curl.
- `touches` widened to the other `CurlCommandRunner` partials that compared the old failure, and `Internals.md`.
- Gates: `Curl.Console` 100% line, 100% branch, 0 failing members. Tests: Console 3981, Conformance 4712,
  Conformance.Extended 1751 passed. `dotnet format --verify-no-changes` on the test project still reports whitespace in files
  this task did not touch (`FitnessStd387Tests.cs`, `FitnessStd417Tests.cs` and others).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5719b5f0 413b340f b6263db0 c271975f.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
