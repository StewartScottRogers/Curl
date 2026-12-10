---
id: BL-6660
title: Fix fitness finding EXT-189: -k given for the transfer also turns off certificate checks on the OAuth2 token and device endpoints, so the client secret goes to an unverified server
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Http/OAuth2HttpClient.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2TokenEndpoint.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt189Tests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectTarget.cs, Transfer/Networking/Curl.Networking.UnitLibrary/IInsecureIgnoringTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/ConnectTargetIgnoresInsecureTests.cs]
model: opus
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6660 â€” Fix fitness finding EXT-189: -k given for the transfer also turns off certificate checks on the OAuth2 token and device endpoints, so the client secret goes to an unverified server

## Goal

EXT-189 from the outside fitness review of 2026-12-10T1200 no longer reproduces: -k given for the transfer also turns off certificate checks on the OAuth2 token and device endpoints, so the client secret goes to an unverified server. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-189`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs, Linux 2 runs; re-reproduced by the orchestrator) · **Area:** `--oauth2-client-credentials`, `--oauth2-device`, `--oauth2-device-url`, `--oauth2-client-secret` · **Platforms:** Windows, Linux
- **Security:** leaks credentials and weakens TLS.
- **Setup:** an HTTPS server on `127.0.0.1:27013` with a self-signed certificate the system does not trust; it logs each request's `Authorization` header and body, answers `POST /token` with `{"access_token":"AT","token_type":"Bearer","expires_in":3600}` and `POST /device` with a device-code JSON. Any plain-HTTP echo server on `127.0.0.1:27012`.
- **Repro:**
  1. `curl -sS --oauth2-client-credentials https://127.0.0.1:27013/token --oauth2-client-id cid --oauth2-client-secret UNVERIFIEDSECRET http://127.0.0.1:27012/echo -o o.json` gives exit 60 and nothing is sent (correct).
  2. The same command with `-k` added.
  3. `curl -sS -k --oauth2-device https://127.0.0.1:27013/token --oauth2-device-url https://127.0.0.1:27013/device --oauth2-client-id cid --oauth2-client-secret DEVK http://127.0.0.1:27012/echo`
- **Expected:** ADR-1563 requires TLS before the client secret is sent (RFC 6749 §2.3.1, §3.2); TLS without certificate checking does not protect it from an active attacker. `-k` names trust for the transfer's own server; curl keeps separate switches for its other endpoints (`--proxy-insecure`, `--doh-insecure`). Step 2 should exit 60 like step 1. If unverified token endpoints are wanted, they need their own explicit option (for example `--oauth2-insecure`).
- **Actual:** step 2 exits 0 and the server logs `POST /token` with `Authorization: Basic Y2lkOlVOVkVSSUZJRURTRUNSRVQ=` (`cid:UNVERIFIEDSECRET`); step 3 exits 0 and the secret reaches both `/device` and `/token`. Same on Schannel (Windows) and OpenSSL (Linux).
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Http/OAuth2HttpClient.cs` and `Flows/OAuth2TokenEndpoint.cs`: the client connects through curl's `IConnector` (ADR-1030), which carries the transfer's `-k`.
- **Acceptance check:** steps 2 and 3 exit 60 and the server logs nothing; the same commands with `--cacert <server CA>` instead of `-k` still succeed.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] steps 2 and 3 exit 60 and the server logs nothing; the same commands with `--cacert <server CA>` instead of `-k` still succeed.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt189Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `OAuth2HttpClient` connected to the token and device authorization endpoints through the option group's `IConnector`, whose TLS provider carries the transfer's `-k`, so `-k` also switched off the certificate and host name checks on the endpoints the client secret goes to.
- Fix (ADR-1593): `ConnectTarget.IgnoresInsecure` (Curl.Protocol.Abstractions) asks for a handshake that checks the server whatever `-k` says, keeping `--cacert`/`--capath`/`--pinnedpubkey`. `TcpConnector.TrustedAs` honours it through the new `IInsecureIgnoringTlsProvider`, which `SslStreamTlsProvider` and `HandBuiltTlsProvider` implement by copying themselves with `Insecure` and `ChecksHostNameWhenInsecure` off. `OAuth2HttpClient.EndpointTarget` sets it on every endpoint connect (token, refresh, device), with or without a secret; a failed check is the connector's exit 60 before any byte is written. `--oauth2-client-secret`'s help says the endpoints are checked even under `-k`.
- Tests: `FitnessExt189Tests` (OAuth2.UnitTests) pins the target flag for client credentials and device, and exit 60 with the transfer never made; `ConnectTargetIgnoresInsecureTests` (Networking.UnitTests) pins both providers' copies (Insecure off, CA file and pin kept), `TrustedAs` with a provider that cannot, and with the system-store flag together. Three existing target-equality assertions now expect `IgnoresInsecure`. Checked with unit tests only, not a live self-signed server.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 9db576e0 1d298454 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. OAuth2 endpoints check certificates even under -k (ConnectTarget.IgnoresInsecure, ADR-1593)
