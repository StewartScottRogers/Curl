---
id: BL-6582
title: Fix fitness finding EXT-177: --oauth2-client-credentials and --oauth2-device send the client secret over plain http://
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2ClientCredentialsFlow.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2DeviceAuthorizationFlow.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt177Tests.cs]
model: opus
requirement: none
created: 2026-12-09
completed:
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

- [ ] both repros exit 2 or 67 before any request, and the logger records nothing; the same commands with `https://` endpoints still send their request.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt177Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` (and `--extended-help` where it describes the option) stays right for the behaviour that changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
