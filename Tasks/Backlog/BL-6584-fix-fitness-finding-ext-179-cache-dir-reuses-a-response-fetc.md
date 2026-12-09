---
id: BL-6584
title: Fix fitness finding EXT-179: --cache-dir reuses a response fetched with an API-key header for a request with a different key
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt179Tests.cs]
model: opus
requirement: none
created: 2026-12-09
completed:
---
# BL-6584 — Fix fitness finding EXT-179: --cache-dir reuses a response fetched with an API-key header for a request with a different key

## Goal

EXT-179 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --cache-dir reuses a response fetched with an API-key header for a request with a different key. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-179`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review lists this as a release blocker for Part B (security or silent data loss).

The finding, verbatim:

- **Severity:** Medium (weakens security: a wrong or missing key gets another key's response) · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--cache-dir`
- **Setup:** an HTTPS server on `127.0.0.1:47001` trusted via `--cacert ca.pem` that answers every GET with 200, `Cache-Control: max-age=600` and a body naming a hit counter.
- **Repro:**
  1. `curl -sS --cache-dir cdk --cacert ca.pem --ssl-no-revoke -H "X-Api-Key: alicekey" https://127.0.0.1:47001/cache/a1`
  2. `curl -sS --cache-dir cdk --cacert ca.pem --ssl-no-revoke -H "X-Api-Key: WRONG" https://127.0.0.1:47001/cache/a1`
  The same happens with `Ocp-Apim-Subscription-Key`.
- **Expected:** ADR-1541's stated consequence is that "a response is reused only for a request with the same credentials". An API-key header is the credential for many HTTP APIs, so step 2 should miss the cache and reach the origin (which would refuse the wrong key).
- **Actual (.NET Windows):** step 2 prints step 1's body (the same hit counter), exit 0; the origin never sees the wrong key. ADR-1541 keys only on `-u`, URL user info, `Authorization`, `--oauth2-bearer` and `--aws-sigv4` (cookies are left out by design): this is a gap in that list, not a regression.
- **Likely location:** `CacheableRequest.CredentialMaterialOf` (HttpCache): key on every `-H` request header except a short list of known non-credential headers, or at least on known API-key headers (`X-Api-Key`, `Api-Key`, `Ocp-Apim-Subscription-Key`, `X-Auth-Token`, …). Alternatively ADR-1541 states the limit and `--cache-dir`'s help text warns about it.
- **Acceptance check:** step 2 reaches the origin (its hit counter increases); repeating step 1 hits the cache.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] step 2 reaches the origin (its hit counter increases); repeating step 1 hits the cache.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt179Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` (and `--extended-help` where it describes the option) stays right for the behaviour that changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
