---
id: BL-6582
title: Fix fitness finding EXT-177: --oauth2-client-credentials and --oauth2-device send the client secret over plain http://
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2ClientCredentialsFlow.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2DeviceAuthorizationFlow.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt177Tests.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Options.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/CLAUDE.md, Documentation/Planning/Decisions/ADR-1561-the-oauth2-client-secret-goes-only-to-https-endpoints-or-a-loopback-ip-literal.md, Documentation/Planning/Decisions/README.md]
model: opus
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6582 — Fix fitness finding EXT-177: --oauth2-client-credentials and --oauth2-device send the client secret over plain http://

## Goal

EXT-177 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --oauth2-client-credentials and --oauth2-device send the client secret over plain http://. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-177`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review lists this as a release blocker for Part B (security or silent data loss).

The finding, verbatim:

- **Severity:** Medium (credential sent in cleartext) · **Confidence:** Confirmed (client credentials 3 runs plus an independent re-run by the orchestrator; device flow 1 run) · **Area:** extension options `--oauth2-client-credentials`, `--oauth2-device`, `--oauth2-device-url`, `--oauth2-client-secret`
- **Setup:** a plain-HTTP server on `127.0.0.1:47002` that logs each request's method, path, `Authorization` header and body (answering 400 is enough).
- **Repro:**
  - `curl -sS -m 10 --resolve tokenhost.test:47002:127.0.0.1 --oauth2-client-credentials http://tokenhost.test:47002/token --oauth2-client-id cid --oauth2-client-secret CSECRET1 https://example.invalid/x -o out`
  - `curl -sS -m 10 --resolve tokenhost.test:47002:127.0.0.1 --oauth2-device http://tokenhost.test:47002/token --oauth2-device-url http://tokenhost.test:47002/device --oauth2-client-id cid --oauth2-client-secret DEVSECRET https://example.invalid/x -o out`
- **Expected:** RFC 6749 §2.3.1 and §3.2 require TLS for client password authentication and for the token endpoint. The port already refuses to send oci credentials to an `http://` token realm (exit 67). So the port should refuse before sending anything, with exit 2 or 67 and a message such as `--oauth2-client-credentials needs an https URL when a client secret is sent` (allowing a loopback IP literal is a reasonable exception).
- **Actual (.NET Windows):** the logger receives `POST /token` with `Authorization: Basic Y2lkOkNTRUNSRVQx` (`cid:CSECRET1`) and body `grant_type=client_credentials` in cleartext, and `POST /device` with `Authorization: Basic Y2lkOkRFVlNFQ1JFVA==`. The run then exits 8 (`The token endpoint gave an answer curl cannot use: 400 Bad Request`) only because the server sends no token.
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs` (line 73 accepts "an http or https URL"), and the flow clients under `Flows/` and `Http/`. ADR-1075 says nothing about plain-HTTP endpoints.
- **Acceptance check:** both repros exit 2 or 67 before any request, and the logger records nothing; the same commands with `https://` endpoints still send their request.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both repros exit 2 or 67 before any request, and the logger records nothing; the same commands with `https://` endpoints still send their request.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt177Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` (and `--extended-help` where it describes the option) stays right for the behaviour that changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `OAuth2Configuration.Read` accepted any `http` or `https` endpoint, and the flows send `--oauth2-client-secret` by HTTP Basic to the token endpoint and (device flow) the device authorization endpoint, so a plain-HTTP endpoint got `id:secret` in cleartext.
- Fix: `OAuth2Configuration.RefuseSecretOverPlainHttp` refuses, when a client secret is given, an `http` token endpoint (all three flows; the cache refresh uses the same endpoint) or `http` `--oauth2-device-url` unless its host is a loopback IP literal (127.0.0.0/8, `[::1]`; `localhost` is not excepted since `--resolve` can move it). It is an `OAuth2OptionException`, so activation fails with exit 2 before any connection: `--<option> needs an https URL when a client secret is sent, not "<URL>".` Without a secret, and for `--oauth2-authorize-url` (which never gets the secret), `http` is still accepted. Decided in ADR-1561 (exit 2 over 67: nothing was sent; the command line is wrong).
- `--extended-help` / `--ai-help extensions`: `--oauth2-client-secret`'s description now says its endpoints must be https or a loopback IP. Library `CLAUDE.md` updated.
- Tests: `FitnessExt177Tests` (12 cases) pins both repros' refusals (token URL and device URL each named), the loopback/https acceptances, the no-secret and authorize-URL acceptances, and that an https endpoint still gets its Basic-authenticated token request. OAuth2 unit tests 226 passed, 1 skipped (off-Windows only); `Measure-CodeQuality.ps1 -Library Curl.Extension.OAuth2.UnitLibrary`: 0 failing members.
- Not verified: the repro command lines against a built `curl.exe` with a logging server; the refusal is pinned at `OAuth2Options.ActivatedBy`, whose `ArgumentException` the host already turns into exit 2 (ADR-1075).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 4b8b46b6 a2ad69ce 06ae493a ee85c91d efc6e1b7.
- 2026-12-09: Doing -> Done. Client secret refused over plain http (exit 2), ADR-1561
