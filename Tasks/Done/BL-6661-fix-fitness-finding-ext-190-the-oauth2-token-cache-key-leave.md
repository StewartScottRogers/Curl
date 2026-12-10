---
id: BL-6661
title: Fix fitness finding EXT-190: the OAuth2 token cache key leaves out the grant type, so a device-flow run silently uses a client-credentials token and the reverse
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Cache/OAuth2TokenCacheKey.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2CachedTokenSource.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt190Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6661 â€” Fix fitness finding EXT-190: the OAuth2 token cache key leaves out the grant type, so a device-flow run silently uses a client-credentials token and the reverse

## Goal

EXT-190 from the outside fitness review of 2026-12-10T1200 no longer reproduces: the OAuth2 token cache key leaves out the grant type, so a device-flow run silently uses a client-credentials token and the reverse. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-190`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows and Linux, both orders) · **Area:** `--oauth2-token-cache`, `--oauth2-client-credentials`, `--oauth2-device` · **Platforms:** Windows, Linux
- **Impact:** silent wrong operation: requests go out under the wrong identity (an application token where a user-delegated one was asked for, or the reverse).
- **Setup:** an HTTPS token server on `127.0.0.1:27011` trusted via `--cacert ca.pem`: `/token` answers `grant_type=client_credentials` with `AT-SECRET-123` and the device-code grant with `AT-DEVICE-777`; `/device` returns a device code. An echo server on `127.0.0.1:27012` shows the `Authorization` header it received.
- **Repro:**
  1. `curl -sS --cacert ca.pem --oauth2-token-cache gt --oauth2-client-credentials https://127.0.0.1:27011/token --oauth2-client-id app1 --oauth2-client-secret APPSECRET http://127.0.0.1:27012/echo` shows `Bearer AT-SECRET-123`.
  2. `curl -sS --cacert ca.pem --oauth2-token-cache gt --oauth2-device https://127.0.0.1:27011/token --oauth2-device-url https://127.0.0.1:27011/device --oauth2-client-id app1 --oauth2-client-secret APPSECRET http://127.0.0.1:27012/echo`
  3. With an empty cache, run step 2 first, then step 1.
- **Expected:** ADR-1034 keys the cache so that "the same command line finds its own token and a different scope or client never borrows one". A device or PKCE token is delegated by a user; a client-credentials token is the application's own; one must not stand in for the other even with the same endpoint and client ID (common with Entra ID or Keycloak clients that allow both flows). Step 2 runs the device flow and sends `AT-DEVICE-777`.
- **Actual:** step 2 sends `Bearer AT-SECRET-123` with no device flow and no sign-in prompt; in the reverse order the client-credentials run sends the user's `AT-DEVICE-777`. The key is only (token endpoint, client ID, scope).
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Cache/OAuth2TokenCacheKey.cs` (add the grant/flow) and `Flows/OAuth2CachedTokenSource.cs`; update ADR-1034.
- **Acceptance check:** step 2 posts to `/device`, then `/token` with the device-code grant, and sends `Bearer AT-DEVICE-777`; the reverse order sends `AT-SECRET-123`; repeating step 1 still hits the cache.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] step 2 posts to `/device`, then `/token` with the device-code grant, and sends `Bearer AT-DEVICE-777`; the reverse order sends `AT-SECRET-123`; repeating step 1 still hits the cache.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt190Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 32dccf56 fe39c5e2 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. token cache key holds the grant
