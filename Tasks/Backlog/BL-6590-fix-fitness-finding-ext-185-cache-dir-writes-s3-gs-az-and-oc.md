---
id: BL-6590
title: Fix fitness finding EXT-185: --cache-dir writes s3, gs, az and oci downloads into the cache directory but never serves them
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt185Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6590 — Fix fitness finding EXT-185: --cache-dir writes s3, gs, az and oci downloads into the cache directory but never serves them

## Goal

EXT-185 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --cache-dir writes s3, gs, az and oci downloads into the cache directory but never serves them. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-185`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (private object bodies are stored on disk under a key without the storage credentials) · **Confidence:** Confirmed (2 runs) · **Area:** `--cache-dir` with storage schemes
- **Setup:** the S3 mock on `127.0.0.1:47001` (trusted via `--cacert ca.pem --ssl-no-revoke`); objects under `/cc/` carry `Cache-Control: max-age=600`; first upload a 20 MB object with `-T big.bin s3://bkt/up/big`.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:47001 curl -sS --cacert ca.pem --ssl-no-revoke --cache-dir cds s3://bkt/up/big -o g.bin`, then `du -sh cds`.
  - Run `… --cache-dir cds s3://bkt/cc/y -o y.bin` twice and watch the server's request counter.
- **Expected:** ADR-1069 scopes the cache to plain HTTP GET, and the storage schemes sign their own requests outside it: they should store nothing (or, if caching them is wanted, store and serve consistently, keyed on their credentials).
- **Actual (.NET Windows):** `cds` grows by 20 MB: one `.entry` file holding the private object body. The second identical request still reaches the server (its counter goes from 15 to 16), so the entry is never used. gs, az and oci downloads write entries too. The key does not include the storage credentials (`AWS_*` environment, SAS, account key), so a later change that serves these entries would hand them to any caller.
- **Likely location:** `CacheableRequest.TargetUriOf` / `HttpCacheTransferHook.ExecuteAsync` (HttpCache) accept s3, gs, az, abfs, abfss and oci contexts.
- **Acceptance check:** after the repro, `cds` holds no entry for a storage URL; https caching is unchanged.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] after the repro, `cds` holds no entry for a storage URL; https caching is unchanged.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt185Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
