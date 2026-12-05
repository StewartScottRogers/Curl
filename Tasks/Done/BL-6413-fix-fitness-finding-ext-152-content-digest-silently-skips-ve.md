---
id: BL-6413
title: Fix fitness finding EXT-152: `--content-digest` silently skips verification when `--compressed` decodes the body
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitLibrary/ContentDigestTransferHook.cs, Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitTests/ContentDigestWithCompressedTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6413 — Fix fitness finding EXT-152: `--content-digest` silently skips verification when `--compressed` decodes the body

## Goal

EXT-152 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--content-digest` silently skips verification when `--compressed` decodes the body. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-152`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--content-digest`
- **Mock:** an HTTP server on `127.0.0.1:39890`: `/gz?m=bad` returns a gzip body with `Content-Encoding: gzip` and a wrong `Content-Digest: sha-256=:eHh4…:` (32 bytes of `x`).
- **Repro:**
  ```
  curl -sS --content-digest "http://127.0.0.1:39890/gz?m=bad" -o o.bin -w "[%{exitcode}]\n"
  curl -sS --content-digest --compressed "http://127.0.0.1:39890/gz?m=bad" -o o.bin -w "[%{exitcode}]\n"
  ```
- **Expected:** the help says it "checks the server's digest fields against the response body"; RFC 9530 defines both digests over the encoded bytes, which curl has before decoding, so the check is possible — or, if skipped, the help says so.
- **Actual (.NET):** the first exits 56 with "Content-Digest sha-256 does not match"; the second exits 0 and prints nothing (the skip is noted only in a source comment).
- **Likely location:** `Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitLibrary/ContentDigestTransferHook.cs` (`IsDecodedByCurl`): hash the bytes before decoding.
- **Acceptance check:** the second command exits 56 with the same message.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the second command exits 56 with the same message.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitTests/ContentDigestWithCompressedTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 6167adfe 166f2362 06ae493a 1e5edaba efc6e1b7.
- 2026-12-05: Added HttpRequestOptions.ContentCodedBodyTap (written by the HTTP body reader before decoding) and a WithContentCodedBodyTap hook helper; --content-digest hashes the encoded bytes under --compressed. Repro (PowerShell HttpListener mock, gzip body, wrong Content-Digest): before the --compressed run exited 0, after 'curl: (56) Content-Digest sha-256 does not match the response body' [56], same as without --compressed.
- 2026-12-05: Doing -> Done. Added HttpRequestOptions.ContentCodedBodyTap (written by the HTTP body reader before decoding) and a WithContentCodedBodyTap hook helper; --content-digest hashes the encoded bytes under --compressed. Repro (PowerShell HttpListener mock, gzip body, wrong Content-Digest): before the --compressed run exited 0, after 'curl: (56) Content-Digest sha-256 does not match the response body' [56], same as without --compressed.
