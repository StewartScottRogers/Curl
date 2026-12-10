---
id: BL-6665
title: Fix fitness finding EXT-193: Linux --cache-dir folder and entries are world-readable (755/644); the OAuth2 token cache is 0600
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheDirectory.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt193Tests.cs]
model: opus
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6665 â€” Fix fitness finding EXT-193: Linux --cache-dir folder and entries are world-readable (755/644); the OAuth2 token cache is 0600

## Goal

EXT-193 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Linux --cache-dir folder and entries are world-readable (755/644); the OAuth2 token cache is 0600. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-193`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Linux 2 runs; Windows inherits the profile ACL and is not affected) · **Area:** `--cache-dir` · **Platforms:** Linux
- **Impact:** other local users can read cached authenticated response bodies (no credential values).
- **Repro** (umask 022; HTTPS server trusted via `ca.pem`, `/cache/u1` answers `Cache-Control: max-age=600`, `/cache/private` answers `Cache-Control: private, max-age=600`):
  1. `curl -sS --cacert ca.pem --cache-dir cdk2 -u alice:PW https://127.0.0.1:27011/cache/u1 -o out`
  2. `curl -sS --cacert ca.pem --cache-dir cdk2 --oauth2-bearer B https://127.0.0.1:27011/cache/private -o out`
  3. `stat -c "%a %n" cdk2 cdk2/*`
- **Expected:** ADR-1541 caches responses to authenticated requests on purpose, keyed on their credentials; like the token cache (ADR-1034: 0600 "as tokens are secrets"), the folder should be created 0700 and entries 0600.
- **Actual:** folder `755`, each `.entry` `644`.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheDirectory.cs` (use `UnixCreateMode`).
- **Acceptance check:** step 3 shows `700` for the folder and `600` for each entry.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] step 3 shows `700` for the folder and `600` for each entry.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt193Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `CacheDirectory.WriteAsync` created the folder with `Directory.CreateDirectory(path)` and each entry with `File.WriteAllBytesAsync`, so on Unix both took the default modes less the umask (`755`/`644` under umask 022).
- Fix: off Windows the folder is created with `Directory.CreateDirectory(path, 0700)` and each entry's temporary file with `FileStreamOptions.UnixCreateMode` `0600` (the atomic move keeps it). An internal constructor flag, as in `OAuth2TokenCacheFile`, lets the Windows tests reach both Unix-only calls, so coverage stays 100% there. ADR-1594 records it; an existing folder keeps its mode.
- Test: `FitnessExt193Tests` - off Windows (`[OSCondition(Exclude, Windows)]`) two writes give a `0700` folder and `0600` entries (the finding's step 3); on Windows the owner-only flag reaches the Unix-only calls; without it the folder and a readable entry are created as before. HttpCache.UnitTests: 182 passed, 1 skipped (the Unix test) on Windows.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 18b92241 cbc7bd05 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. cache-dir folder 0700 and entries 0600 off Windows; FitnessExt193Tests pins it
