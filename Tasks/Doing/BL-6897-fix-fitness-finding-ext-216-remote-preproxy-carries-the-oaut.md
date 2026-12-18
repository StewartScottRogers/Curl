---
id: BL-6897
title: Fix fitness finding EXT-216: remote --preproxy carries the OAuth2 client secret over plain http
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs]
requirement: none
created: 2026-12-18
completed:
---
# BL-6897 — Fix fitness finding EXT-216: remote --preproxy carries the OAuth2 client secret over plain http

## Goal

EXT-216 no longer reproduces: a remote --preproxy makes the OAuth2 client-secret over plain http refusal fire (exit 2), as -x does.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Medium, credential leak. This is a security blocker for release (the review's verdict). Related earlier fixes: EXT-201 (ADR-1546, ADR-1621).

The finding(s), verbatim:

### EXT-216: a remote `--preproxy` carries the OAuth2 client secret over plain http in clear text, bypassing the plain-http secret refusal

- **Severity:** Medium (credential leak) · **Confidence:** Confirmed (Windows ×1 by the reviewer and once by the orchestrator; Linux ×2, client credentials and device flow) · **Area:** `--oauth2-client-credentials`, `--oauth2-device`, `--preproxy` · **Platform:** Windows, Linux
- **Server:** a SOCKS5 logger bound to a non-loopback address of the machine (`<IP>:PS`) that accepts any CONNECT, records the bytes and answers 500; an HTTP proxy address on `127.0.0.1:PX` (nothing needs to listen there).
- **Repro:** `curl -m 5 --preproxy socks5://<IP>:PS -x http://127.0.0.1:PX --oauth2-client-credentials http://127.0.0.1:P/token --oauth2-client-id offhost --oauth2-client-secret PREPROXYSECRET http://127.0.0.1:P/echo`
- **Expected:** the port's rule (ADR-1546, ADR-1621, the EXT-201 fix), which it already applies to `-x`, `ALL_PROXY`, `http_proxy` and `--socks5-hostname` pointing at a remote host: a client secret goes over plain http only when the request never leaves the machine. So: exit 2, `curl: (2) --oauth2-client-credentials needs an https URL when a client secret is sent, not "http://127.0.0.1:P/token".` The orchestrator confirmed that `-x socks5h://<IP>:PS` with the same token URL gives exactly this refusal.
- **Actual:** the SOCKS server at `<IP>` receives `CONNECT 127.0.0.1:PX`, then in clear text: `POST http://127.0.0.1:P/token HTTP/1.1`, `Authorization: Basic b2ZmaG9zdDpQUkVQUk9YWVNFQ1JFVA==` (`offhost:PREPROXYSECRET`), and `grant_type=client_credentials`. The command exits 8 (`The token endpoint gave an answer curl cannot use: 500 x`) only because the logger answered 500. The device flow (`--oauth2-device … --oauth2-device-url …`) leaks the same way.
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs:123`, `ProxiedPlainHttpSecretRefusal(proxy, noProxy)`, called from `Options/OAuth2TransferHook.cs:192`: it looks only at `context.Proxy`. Also refuse when a pre-proxy is set whose host is not a loopback literal.
- **Acceptance check:** the repro exits 2 with the "needs an https URL" message and the SOCKS log stays empty; `--preproxy socks5://127.0.0.1:<p>` still works.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [ ] The acceptance check of EXT-216 holds on the platforms the finding names.
- [ ] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 815a72ee 67289245 06ae493a c271975f efc6e1b7.
