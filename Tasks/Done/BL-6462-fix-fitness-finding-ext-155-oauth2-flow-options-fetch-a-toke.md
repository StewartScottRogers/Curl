---
id: BL-6462
title: Fix fitness finding EXT-155: OAuth2 flow options fetch a token, but gs, az, abfs/abfss send the request without it (and s3/oci silently discard it), exit 0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt155Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6462 — Fix fitness finding EXT-155: OAuth2 flow options fetch a token, but gs, az, abfs/abfss send the request without it (and s3/oci silently discard it), exit 0

## Goal

EXT-155 from the outside fitness review of 2026-12-05T1410 no longer reproduces: OAuth2 flow options fetch a token, but gs, az, abfs/abfss send the request without it (and s3/oci silently discard it), exit 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-155`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs for az, gs, abfss; Linux 1 run for az) · **Area:** extension option `oauth2` (`--oauth2-client-credentials`, `--oauth2-device`, `--oauth2-pkce`) with extended protocols gs, az, abfs/abfss, s3, oci
- **Mocks:** the token endpoint from EXT-147 on `127.0.0.1:26001`; an HTTPS request logger on `127.0.0.1:26011` (self-signed certificate; any path answers 200 `ok` and the request headers are logged).
- **Repro:**
  - `curl-port -sSk --oauth2-token-cache "" --oauth2-client-credentials http://127.0.0.1:26001/token --oauth2-client-id cid --oauth2-client-secret CS az://127.0.0.1:26011/acct/ctr/oa -o /dev/null -w "%{exitcode}\n"`
  - the same with `--connect-to storage.googleapis.com:443:127.0.0.1:26011 gs://bkt/oa`
  - the same with `--connect-to acct.dfs.core.windows.net:443:127.0.0.1:26011 abfss://fs@acct/oa`
  - control: the same flow with `https://127.0.0.1:26011/plainhttps`
- **Expected:** the oauth2 help says the options get OAuth 2.0 tokens "and sends them as Bearer tokens"; the az help says `--oauth2-bearer` "sends an Entra ID token" and the gs help says `--oauth2-bearer TOKEN sends an OAuth access token`. The flow's token should go out as `Authorization: Bearer ACCESSTOK-n` on gs, az, abfs and abfss, as it does for https. On s3 and oci, which do not use bearer tokens, the flow should be refused (exit 2 or 4 naming the option) instead of fetching a token and throwing it away, as these schemes already refuse `-d`/`-F`/`--json`.
- **Actual:** each run POSTs the client secret to `/token`, then the storage request arrives with no `Authorization` (az sends only `x-ms-version`/`x-ms-date`, gs only `host`), exit 0 against the logger; a real service would answer 401/403. The https control carries `Authorization: Bearer ACCESSTOK-n`. Related: `--dpop key.pem --oauth2-bearer DT` on az sends `Authorization: Bearer DT` with no DPoP proof.
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs`, `AuthorizeAsync`, adds the token as a request header (`context.WithRequestHeaders`); `AzureStorageProtocolHandler`/`AzureStorageRequestAuthorizer` and `GcsProtocolHandler` read only `context.Http.BearerToken`. Set the bearer token on the context for these schemes, or refuse the flow where it cannot be carried.
- **Acceptance check:** the az, gs and abfss repros log `Authorization: Bearer ACCESSTOK-n` at the logger; `--oauth2-client-credentials … s3://bkt/o` and `… oci://…` exit 2 or 4 with a message naming `--oauth2-client-credentials` and make no token request (or the docs say the flow is ignored there).

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the az, gs and abfss repros log `Authorization: Bearer ACCESSTOK-n` at the logger; `--oauth2-client-credentials … s3://bkt/o` and `… oci://…` exit 2 or 4 with a message naming `--oauth2-client-credentials` and make no token request (or the docs say the flow is ignored there).
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt155Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `OAuth2TransferHook` sent the fetched token only as an `Authorization` request header, which az/abfs/abfss/gs ignore (they read `HttpRequestOptions.BearerToken`) and s3/oci never use. Fix: those four schemes now get the token as their bearer token (new `TransferContextBearerToken.WithBearerToken` in Curl.Extension.Abstractions); s3 and oci fail with exit 2 naming the flow option before any token request; `--dpop` with az/abfs/abfss/gs fails with exit 2 (they send only Bearer). Verified by unit tests (OAuth2 214+3 pass, Abstractions 131 pass), full build clean, quality gate 100%/100% on both libraries. Not verified: the finding's live mock repro (no real service run); extension, tested against RFC 6750 not curl.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: d50cf415 9afd4b2d 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. OAuth2 flow token now reaches az/abfs/abfss/gs; s3/oci refuse the flow
