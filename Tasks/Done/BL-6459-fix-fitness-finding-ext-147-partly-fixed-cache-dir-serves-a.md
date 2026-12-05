---
id: BL-6459
title: Fix fitness finding EXT-147 (PARTLY FIXED): `--cache-dir` serves a response fetched with `--user-from-keychain` or an OAuth2 flow token to later requests with no credentials or other credentials, without contacting the server
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CredentialSupplyingOptions.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheExtension.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt147Tests.cs, Documentation/Planning/Decisions/ADR-1541-cache-dir-keys-an-entry-on-a-sha-256-of-the-requests-credentials.md]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6459 — Fix fitness finding EXT-147 (PARTLY FIXED): `--cache-dir` serves a response fetched with `--user-from-keychain` or an OAuth2 flow token to later requests with no credentials or other credentials, without contacting the server

## Goal

EXT-147 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `--cache-dir` serves a response fetched with `--user-from-keychain` or an OAuth2 flow token to later requests with no credentials or other credentials, without contacting the server. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-147`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (reviewer: Windows 2 runs, Linux 1 run for the OAuth2 case; orchestrator re-ran it on Windows) · **Area:** extension option `--cache-dir` with `--user-from-keychain` and with the OAuth2 flows (`--oauth2-client-credentials`, `--oauth2-pkce`, `--oauth2-device`) · **Flag:** weakens security (the server's credential check is bypassed)
- **Status:** the `-u` case of report 2026-12-04 is fixed: `-u alice:pa`, then a request with no credentials or `-u bob:wrong`, now reaches the server. Credentials that a hook adds (keychain, OAuth2 flow) are still not part of the cache key.
- **Mock (Python, `127.0.0.1:26001`):** every GET answers 200 with the headers named in `hdr=` query items and the body `auth=<Authorization header or "none">`; `POST /token` answers `{"access_token":"ACCESSTOK-<n>","token_type":"Bearer","expires_in":3600}` with n counting up.
- **Repro (Windows):**
  1. `cmdkey /generic:ck-alice /user:alice /pass:alice` and `cmdkey /generic:ck-kuser /user:kuser /pass:KCPW9`
  2. `U="http://127.0.0.1:26001/s1?hdr=Cache-Control:max-age=600"`
  3. `curl-port -sS --cache-dir cdk --user-from-keychain ck-alice "$U"` → `auth=Basic YWxpY2U6YWxpY2U=`
  4. `curl-port -sS --cache-dir cdk "$U"` (no credentials)
  5. `curl-port -sS --cache-dir cdk --user-from-keychain ck-kuser "$U"` (another identity)
  6. `U2="http://127.0.0.1:26001/o1?hdr=Cache-Control:max-age=600"`; `curl-port -sS --cache-dir cdk --oauth2-token-cache "" --oauth2-client-credentials http://127.0.0.1:26001/token --oauth2-client-id cid --oauth2-client-secret S "$U2"`, then `curl-port -sS --cache-dir cdk "$U2"`
- **Expected (ADR-1541):** "A response is reused only for a request with the same credentials. A wrong password, another user or no credentials misses, reaches the origin…". Step 4 prints `auth=none`, step 5 `auth=Basic a3VzZXI6S0NQVzk=`, the second request of step 6 `auth=none`, each after a request reaches the server.
- **Actual:** steps 4 and 5 print `auth=Basic YWxpY2U6YWxpY2U=` (alice's response) and step 6's second request prints `auth=Bearer ACCESSTOK-1`, all exit 0, and the server logs no request for any of them. Linux gives the same for the OAuth2 case.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs`, `CredentialMaterialOf`, reads only `context.Credentials`, URL user information, a `-H Authorization`, `--oauth2-bearer` and `--aws-sigv4`. The OS credential store and OAuth2 hooks add their credentials after the cache hook builds its key. Run the cache lookup after the credential hooks, or add the keychain entry name and the OAuth2 flow (token endpoint, client id, scope) to the key material.
- **Acceptance check:** in steps 4, 5 and 6 the server logs a request each time and the output is `auth=none`, `auth=Basic a3VzZXI6S0NQVzk=` and `auth=none`; repeating step 3 still hits the cache.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] in steps 4, 5 and 6 the server logs a request each time and the output is `auth=none`, `auth=Basic a3VzZXI6S0NQVzk=` and `auth=none`; repeating step 3 still hits the cache.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/FitnessExt147Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: the `--cache-dir` hook is listed in `ExtensionTransferHookCatalogue` before the OAuth 2.0 hook and the `--user-from-keychain` hook, so it keyed the request (`CacheableRequest.CredentialMaterialOf`) before they added the token or the stored credential; their requests had the no-credential key.
- Fix: `CredentialSupplyingOptions.MaterialOf` turns the credential-supplying extension options the option group gave (`--user-from-keychain`, the three OAuth 2.0 flow options, `--oauth2-client-id`, `-client-secret`, `-scope`, `-device-url`, `-authorize-url`, and `--privacy-pass`, which has the same shape) into labelled lines; `HttpCacheExtension.HookFor` passes them to the hook, and `CredentialMaterialOf` adds them as one `options=` line. Named by string, since an extension never references another (ADR-0999). Moving the hook was rejected (it would sit inside the segmented download, HAR and DPoP hooks). ADR-1541 updated with the decision.
- Measured end to end on Windows with the Debug `curl.exe`, a PowerShell `TcpListener` mock on 127.0.0.1:26001 (the finding's mock rebuilt) and `cmdkey` entries ck-alice/ck-kuser (deleted afterwards): step 3 `auth=Basic YWxpY2U6YWxpY2U=` (1 server request); step 4 `auth=none` (1); step 5 `auth=Basic a3VzZXI6S0NQVzk=` (1); step 3 again from the cache (0); step 6 first `auth=Bearer ACCESSTOK-1` (token + GET), second `auth=none` (1). All exit 0.
- Not measured: Linux (libsecret) and macOS keychain end to end; the key material is platform-neutral, and `FitnessExt147Tests` runs on all three. `--oauth2-device` and `--oauth2-pkce` end to end (covered by the unit test through their option names).
## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 13e3fa22 13dd78d4 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. --cache-dir keys entries on the credential-supplying extension options; steps 4-6 reach the server, step 3 repeated hits the cache
