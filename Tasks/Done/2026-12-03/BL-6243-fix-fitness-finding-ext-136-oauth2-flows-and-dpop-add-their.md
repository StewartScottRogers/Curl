---
id: BL-6243
title: Fix fitness finding EXT-136: OAuth2 flows and --dpop add their own Authorization header next to a user -H Authorization so two are sent
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs, Curl.Extension.Dpop.UnitLibrary/DpopTransferHook.cs, Curl.Extension.OAuth2.UnitTests/OAuth2AuthorizationHeaderConflictTests.cs, Curl.Extension.Dpop.UnitTests/DpopAuthorizationHeaderConflictTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6243 — Fix fitness finding EXT-136: OAuth2 flows and --dpop add their own Authorization header next to a user -H Authorization so two are sent

## Goal

EXT-136 from the outside fitness review of 2026-12-02T1448 no longer reproduces: OAuth2 flows and --dpop add their own Authorization header next to a user -H Authorization so two are sent. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent wrong request) · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** extension options `--oauth2-client-credentials` (and the other OAuth2 flows) and `--dpop`, both platforms.
- **Mock servers:** a token endpoint on `127.0.0.1:48001`: `POST /token` answers `{"access_token":"ACCESSTOK-n","token_type":"Bearer","expires_in":3600}`; a raw request logger on `127.0.0.1:48003`. `ec-p256-pkcs8.pem` is any P-256 private key in PKCS#8.
- **Repro:**
  1. `curl -sS --oauth2-token-cache "" --oauth2-client-credentials http://127.0.0.1:48001/token --oauth2-client-id cid -H "Authorization: Bearer HDRTOK7" http://127.0.0.1:48003/res`
  2. the same with `-H "Authorization:"` and URL `http://127.0.0.1:48003/b`
  3. `curl -sS --dpop ec-p256-pkcs8.pem --oauth2-bearer BTOK -H "Authorization: Bearer HDRTOK7" http://127.0.0.1:48003/a`
- **Expected (port's own rules):** a `-H` header of the same name wins over a generated one: `--oauth2-bearer` with `-H "Authorization: …"` already sends only the `-H` value; ADR-1146 says the "-H field of same name" wins; ADR-1347 refuses a conflicting `-H DPoP:` with exit 2; RFC 9110 §11.6.2 allows one `Authorization` value. So request 1 has one `Authorization: Bearer HDRTOK7` (or the run exits 2 naming the conflict), request 2 has none, request 3 has one.
- **Actual (.NET):** request 1 carries both `Authorization: Bearer HDRTOK7` and `Authorization: Bearer ACCESSTOK-9`; request 2 still carries `Authorization: Bearer ACCESSTOK-11`; request 3 carries `Authorization: Bearer HDRTOK7`, a `DPoP` proof and `Authorization: DPoP BTOK`. All exit 0; `--har` records both headers.
- **Likely location:** `Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs` (~lines 117–125): `context.WithRequestHeaders([authorization])` without checking `context.Http.Headers`; the same in the DPoP hook.
- **Acceptance check:** request 1 has exactly one `Authorization` header (`Bearer HDRTOK7`) or exits 2 naming the conflict; request 2 has none; request 3 has exactly one.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] request 1 has exactly one `Authorization` header (`Bearer HDRTOK7`) or exits 2 naming the conflict; request 2 has none; request 3 has exactly one.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extension.OAuth2.UnitTests/OAuth2AuthorizationHeaderConflictTests.cs`, `Curl.Extension.Dpop.UnitTests/DpopAuthorizationHeaderConflictTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

A user `-H` header named `Authorization` (any value, or empty to remove it) now wins: the OAuth2 hook sends the transfer as it is and asks no endpoint, so requests 1 and 2 of the finding carry exactly one Authorization header and none; `--dpop` adds no `Authorization: DPoP` for `--oauth2-bearer` beside it and binds no `ath` to the unused bearer token (request 3 carries one). New tests: OAuth2AuthorizationHeaderConflictTests, DpopAuthorizationHeaderConflictTests. Verified: whole-solution `dotnet build` 0 warnings 0 errors; fast tests OAuth2 207 passed, Dpop 53 passed, Console 3591 passed, Composition 84 passed.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 70d1e11a c9e42ed2 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Fixed and tested
