---
id: BL-6584
title: Fix fitness finding EXT-179: --cache-dir reuses a response fetched with an API-key header for a request with a different key
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CLAUDE.md, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt179Tests.cs, Documentation/Planning/Decisions/ADR-1571-cache-dir-keys-an-entry-on-every-request-header-field-not-known-to-carry-no-credential.md, Documentation/Planning/Decisions/README.md]
model: opus
requirement: none
created: 2026-12-09
completed: 2026-12-09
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

- [x] step 2 reaches the origin (its hit counter increases); repeating step 1 hits the cache.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt179Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` (and `--extended-help` where it describes the option) stays right for the behaviour that changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: ADR-1541's credential material listed only `-u`, URL user info, `Authorization`, `--oauth2-bearer` and `--aws-sigv4`, so an API-key header (`X-Api-Key`, `Ocp-Apim-Subscription-Key`, ...) did not change the cache key.
- Fix (ADR-1571, a deny list): `CacheableRequest.CredentialMaterialOf` now adds a `header.<lower-cased name>=<value>` line, sorted, for every request header field except a short list known to carry no credential (Accept, Accept-Charset, Accept-Encoding, Accept-Language, Cache-Control, Pragma, Connection, Keep-Alive, TE, User-Agent, Referer; `Authorization` keeps its own line). A credential field the list does not know costs a miss, never another key's response. `-H "Cookie: ..."` is now keyed; the cookie engine (`-b`, `CookieStrings`) still is not. Requests with no keyed field keep their old key. Hashed together with ADR-1567's TLS trust material.
- Tests: `FitnessExt179Tests` (a wrong key and no key reach the origin, the same key hits, for X-Api-Key, Ocp-Apim-Subscription-Key, Api-Key, X-Auth-Token, Cookie; unkeyed fields keep the key; `-H` order does not matter; no key in clear in the directory; the material's format). HttpCache.UnitTests 170/170 green. No existing test pinned the old behaviour.
- `--ai-help` / `--extended-help`: the option's text does not describe the key, so nothing there changes.
- Not verified: no live repro against a real HTTPS origin with the published binary; the hook is exercised in-process as the finding's steps.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 92afeb17 fb15b3ab 06ae493a ee85c91d efc6e1b7.
- 2026-12-09: Doing -> Done. API-key and other non-negotiation request headers now key --cache-dir entries (ADR-1571)
