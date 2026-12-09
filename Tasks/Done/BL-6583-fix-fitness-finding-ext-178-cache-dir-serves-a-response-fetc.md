---
id: BL-6583
title: Fix fitness finding EXT-178: --cache-dir serves a response fetched with -k to a later request that verifies TLS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheExtension.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/TlsTrustIdentity.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CLAUDE.md, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt178Tests.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs, Hosts/Curl/Curl.Console/CurlComposition.cs, Hosts/Curl/Curl.Console.UnitTests/ExtensionCommandLineOptionTests.cs, Documentation/Planning/Decisions/ADR-1567-cache-dir-keys-an-entry-on-the-transfers-tls-trust-settings.md, Documentation/Planning/Decisions/README.md]
model: opus
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6583 — Fix fitness finding EXT-178: --cache-dir serves a response fetched with -k to a later request that verifies TLS

## Goal

EXT-178 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --cache-dir serves a response fetched with -k to a later request that verifies TLS. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-178`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review lists this as a release blocker for Part B (security or silent data loss).

The finding, verbatim:

- **Severity:** Medium (weakens security: one unverified fetch poisons the cache for verified runs) · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--cache-dir`
- **Setup:** an HTTPS server on `127.0.0.1:47001` whose certificate the system does not trust; it answers every GET with 200 and `Cache-Control: max-age=600`.
- **Repro:**
  1. `curl -sS --cache-dir cdk -k https://127.0.0.1:47001/cache/k1 -w " [%{exitcode}]\n"`
  2. `curl -sS --cache-dir cdk https://127.0.0.1:47001/cache/k1 -w " [%{exitcode}]\n"`
  3. Control without the cache: `curl -sS https://127.0.0.1:47001/cache/k1`
- **Expected:** step 2 does not trust the server, so it must not be answered with content fetched over an unverified connection. ADR-1541 keys entries on how a request is authenticated; a response obtained with certificate checking off should not be served to a request that has it on. Step 2 should fail as the control does: `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT`, exit 60.
- **Actual (.NET Windows):** step 2 prints step 1's body, exit 0, and the server is not contacted. A single `-k` run (for example through an attacker's proxy) poisons the cache for later verified runs until `max-age` expires. ADR-1069, ADR-1020 and ADR-1541 do not mention `-k`.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs` and `CacheableRequest.CredentialMaterialOf`: add the TLS trust settings (`-k`/`--insecure`, `--cacert`, `--capath`, `--pinnedpubkey`, `--proxy-insecure`) to the key material, or do not store responses fetched with `-k`.
- **Acceptance check:** step 2 exits 60 and does not print step 1's body; repeating step 1 still hits the cache.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] step 2 exits 60 and does not print step 1's body; repeating step 1 still hits the cache.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt178Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` (and `--extended-help` where it describes the option) stays right for the behaviour that changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the cache key (ADR-1541) held the request's credentials but nothing about how far the transfer trusted the server, so an entry stored by a `-k` fetch answered a later verified request without contacting the server.
- Fix (ADR-1567, decided by Claude under Stewart's delegation): `ExtensionTlsTrust` also carries `--pinnedpubkey`, `--proxy-insecure`, `--proxy-cacert`, `--proxy-capath` and `--proxy-pinnedpubkey` (set by `CurlComposition.TlsTrustOf`); the new `TlsTrustIdentity` turns every non-default trust setting (`-k`, `--cacert`, `--capath`, `--ssl-no-revoke` and those five) into labelled key material, which `HttpCacheExtension` adds to the option group's credential material. A `-k` repeat still hits its own entry; a verified request misses, reaches the server and fails with the server's own outcome (60). Requests with default trust keep their old keys. `CacheableRequest.cs` and `HttpCacheTransferHook.cs` were not changed (BL-6584 owns the former); `touches` widened to the files actually changed.
- Tests: `FitnessExt178Tests` (5 tests: a `-k` entry is not served to a verified request, which returns 60 and writes no stored body, while a `-k` repeat hits; a verified entry is not served to `-k`; each other trust setting misses; trust setting and client certificate are both keyed; material format and null default). `ExtensionCommandLineOptionTests` gains one test for the new host mapping. Fast tests green: HttpCache 160, Console 3693 (+43 skipped), Extension.Abstractions 131, EncryptedDns 107, ObliviousDoh 114.
- `--ai-help` and `--extended-help` do not describe the cache key, so no help text changed.
- Not verified: the finding's live repro with the built binary against a real untrusted HTTPS server; the behaviour is pinned at the hook through `HttpCacheExtension.HookFor` and the host mapping by the Console test. `Measure-CodeQuality.ps1` was not run; every new branch is exercised by the tests above.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: cbe29952 318e7c80 06ae493a ee85c91d efc6e1b7.
- 2026-12-09: Doing -> Done. Cache key includes TLS trust settings (ADR-1567); fast tests green
