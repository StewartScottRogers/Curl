---
id: BL-6707
title: Fix fitness finding EXT-210: --cache-dir serves one -b session's private response to another -b session and to anonymous requests, while -H "Cookie: …" is keyed
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CLAUDE.md, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt210Tests.cs, Documentation/Planning/Decisions/ADR-1614-cache-dir-keys-b-cookie-strings-and-leaves-cookie-file-transfers-uncached.md]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6707 â€” Fix fitness finding EXT-210: --cache-dir serves one -b session's private response to another -b session and to anonymous requests, while -H "Cookie: …" is keyed

## Goal

EXT-210 from the outside fitness review of 2026-12-10T2143 no longer reproduces: --cache-dir serves one -b session's private response to another -b session and to anonymous requests, while -H "Cookie: …" is keyed. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows ×2, Linux ×2) · **Area:** `--cache-dir` with `-b`
- **Impact:** silent wrong operation; another session's response is served. Only when the server sends no `Vary: Cookie` (with it, each session got its own response).
- **Setup:** an HTTPS server, trusted through `ca.pem`, whose `/cache/private` answers `Cache-Control: private, max-age=600`, `ETag: "c1"`, no `Vary`.
- **Repro:**
  1. `curl -sS --cacert ca.pem --cache-dir cd2 -b s=1 https://127.0.0.1:27011/cache/private -o o1`
  2. the same with `-b s=2`
  3. the same with no `-b`
  4. contrast: `-H "Cookie: s=1"` then `-H "Cookie: s=2"` on `/cache/p2`
  5. cookie jars: `-b jar1.txt` then `-b jar2.txt`
- **Expected:** ADR-1571 says "a session cookie authenticates as a key does" and keys a `-H` `Cookie`; ADR-1541 reuses a response stored with credentials only for the same credentials. A `-b name=value` string is the same `Cookie` header chosen for this request. Steps 2 and 3 (and the jar2 run) should each reach the origin.
- **Actual:** steps 2 and 3 and the jar2 run are answered from the cache (0 origin hits; the origin only ever saw `Cookie: s=1`). The `-H` variant reaches the origin twice. (ADR-1541 excludes cookie-engine cookies; this finding is the inconsistency with ADR-1571 and the cross-session reuse.)
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs`, `CredentialMaterialOf`: add the `-b` string cookies and the jar cookies that match the request.
- **Acceptance check:** steps 1–3 give 3 origin hits; repeating step 1 gives 0.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `CacheableRequest.CredentialMaterialOf` keyed `-H` `Cookie` (ADR-1571) but not the `-b name=value` strings, and the hook cannot see which cookie-file cookies the engine sends.
- Fix (ADR-1614): the `-b` strings the request sends are keyed under a `cookie=` line; a transfer that reads a `-b` cookie file is not cacheable (neither answered nor stored). Steps 1-3 now each reach the origin, a repeat of step 1 hits, and each jar run reaches the origin.
- `FitnessExt210Tests` pins it. HttpCache.UnitTests 186 passed; Conformance.Extended.UnitTests 1739 passed; Measure-CodeQuality on Curl.Extension.HttpCache.UnitLibrary: 100% line and branch, 0 failing members, worst CRAP 10.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. --cache-dir keys the -b cookie strings and leaves cookie-file transfers uncached (ADR-1614); FitnessExt210Tests pin it.
