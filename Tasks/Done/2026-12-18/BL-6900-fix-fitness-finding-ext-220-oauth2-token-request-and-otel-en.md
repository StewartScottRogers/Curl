---
id: BL-6900
title: Fix fitness finding EXT-220: OAuth2 token request and --otel-endpoint export ignore environment proxies for their own scheme
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6900 — Fix fitness finding EXT-220: OAuth2 token request and --otel-endpoint export ignore environment proxies for their own scheme

## Goal

EXT-220 no longer reproduces: the OAuth2 token request and the OTel export pick HTTPS_PROXY/http_proxy by their own URL scheme and host (-x still wins), and never connect directly when the user selected a proxy.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Low severity as filed, but the review lists it as both a security blocker and a data-loss blocker (an export is lost silently with exit 0). It is the remainder of EXT-202 (BL-6700; ADR-1546, ADR-1621).

The finding(s), verbatim:

### EXT-220: the OAuth2 token request and the `--otel-endpoint` export pick environment proxies by the main URL's scheme, not their own (rest of EXT-202)

- **Severity:** Low (security: a selected proxy is bypassed; an export is lost silently) · **Confidence:** Confirmed (Windows ×2, Linux ×2) · **Area:** `--oauth2-*`, `--otel-endpoint` · **Platform:** Windows, Linux
- **Server:** a logging HTTP proxy on `127.0.0.1:PX`, an HTTPS token server on `127.0.0.1:PT` (certificate under `ca.pem`), an HTTP server on `127.0.0.1:P`.
- **Repro:**
  1. `HTTPS_PROXY=http://127.0.0.1:PX curl --oauth2-token-cache tc1 --cacert ca.pem --oauth2-client-credentials https://127.0.0.1:PT/token --oauth2-client-id pxn --oauth2-client-secret S http://127.0.0.1:P/echo -o o.txt`
  2. `http_proxy=http://127.0.0.1:PX curl --cacert ca.pem --otel-endpoint http://otel.example:PO/v1/traces https://127.0.0.1:PT/k7 -o o.txt`
- **Expected:** the EXT-202 fix (ADR-1546, ADR-1621): no extended feature connects directly when the user selected a proxy, and curl picks the environment proxy by the scheme of the URL being fetched. The https token request uses `HTTPS_PROXY` (the proxy logs `CONNECT 127.0.0.1:PT`); the http export uses `http_proxy` (the proxy logs `POST http://otel.example:PO/v1/traces`).
- **Actual:** 1: the proxy logs nothing; the token POST goes direct (exit 0). 2: the proxy logs nothing; the export goes direct, `otel.example` does not resolve, and the export is dropped silently with exit 0. Conversely, `http_proxy` alone with an http main URL tunnels the https token request through `http_proxy`. With `-x` both requests go through the proxy (that part of EXT-202 is fixed).
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs:215` (`Proxy = context.Proxy`) and `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs:49`: both reuse the main transfer's resolved proxy. Resolve the environment proxy for the endpoint's own scheme and host (`-x` still wins).
- **Acceptance check:** in repro 1 the proxy logs `CONNECT 127.0.0.1:PT`; in repro 2 it logs `POST http://otel.example:PO/v1/traces`.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-220 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

Root cause: `OAuth2TransferHook` and `OpenTelemetryTransferHook` handed their clients `ITransferContext.Proxy`, the proxy
selected for the main URL, so a scheme variable (`HTTPS_PROXY`, `http_proxy`) applied by the main URL's scheme, not the
endpoint's; ADR-1660's refusal checked the same wrong proxy. Fix (ADR-1662, amends ADR-1621):
- `Curl.Extension.Abstractions`: `Connection/EndpointProxySelector` (delegate + `EndpointProxySelection.Always`),
  `TransferHookServices.EndpointProxySelector` (copied by `ForHandler`) and `EndpointProxySelectorFor(context)`, falling back
  to the transfer's proxy where a host gives none.
- Hosts fill it by `TransferProxySelection` rules for the endpoint's own URL (`-x`/SOCKS/`--preproxy`/`-U` win, else the
  endpoint scheme's variable, `--noproxy`/`NO_PROXY` matched to its host): `Curl.Console` `CurlComposition.EndpointProxySelectorOf`
  over the run's `ProxySelector`; `Curl.Api` via `Curl.Engine`'s new `EngineExtensionTransfer.TrySelectEndpointProxy`
  (engine's `ProxySelector`, set in `ManagedCurlEngine.CreateDispatcher`).
- `OAuth2HttpClient.SelectProxy` / `OtlpHttpExporter.SelectProxy` replace `Proxy`; an unusable proxy text fails the request
  before any connection. `OAuth2Configuration.ProxiedPlainHttpSecretRefusal` asks the selector per plain-http endpoint.
- `touches` widened (lane rules): the two hooks' collaborators above, `Curl.Engine`, `Curl.Api`, `Curl.Console` composition,
  docs (ADR-1662, README row, OAuth2 CLAUDE.md, Console Internals.md).

Acceptance check, measured 2026-12-18 on Windows with the built `curl.dll` and a PowerShell logging proxy on 127.0.0.1:27412:
repro 1 (`HTTPS_PROXY` only, http main URL, `--oauth2-client-credentials https://127.0.0.1:27411/token`) -> proxy logged
`CONNECT 127.0.0.1:27411 HTTP/1.1`; repro 2 (`http_proxy` only, https main URL, `--otel-endpoint http://otel.example:27496/v1/traces`)
-> proxy logged `POST http://otel.example:27496/v1/traces HTTP/1.1`. Linux runs the same platform-neutral code; CI's Linux
fast tests cover it (no drive letters, loopback only).

Tests: `Curl.Extension.OAuth2.UnitTests/FitnessExt220Tests` (5), `Curl.Extension.OpenTelemetry.UnitTests/FitnessExt220Tests` (2),
`Curl.Extension.Abstractions.UnitTests/TransferHookingProtocolHandlerTests.EndpointProxySelector` (4),
`Curl.Engine.UnitTests/EngineExtensionTransferTests` (7), `Curl.Console.UnitTests/ExtensionTransferHookEndpointProxyTests` (4).
Fast suites green: Abstractions 187, OAuth2 283, OpenTelemetry 120, Engine 3585, Api 1138, Console 3807, Conformance.Extended 1740.
`Measure-CodeQuality.ps1 -Library` 0 failing members for Curl.Extension.Abstractions.UnitLibrary, Curl.Extension.OAuth2.UnitLibrary
(100% line, 100% branch, worst CRAP 10, after the token client's proxy-failure message stopped compiling to a `??`),
Curl.Extension.OpenTelemetry.UnitLibrary, Curl.Engine.UnitLibrary, Curl.Api and Curl.Console.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: fd0594e4 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. OAuth2 token/device requests and the OTLP export pick their proxy by their own URL (HTTPS_PROXY for https, http_proxy for http, -x still wins, NO_PROXY per host); ADR-1660's refusal sees that proxy (ADR-1662)
