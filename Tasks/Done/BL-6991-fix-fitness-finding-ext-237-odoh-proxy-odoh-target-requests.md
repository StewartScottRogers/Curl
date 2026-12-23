---
id: BL-6991
title: Fix fitness finding EXT-237: `--odoh-proxy`/`--odoh-target` requests bypass a SOCKS proxy given with `-x`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/Http/ObliviousDohHttpClient.cs, Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/ObliviousDohResolverHook.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Resolution, Hosts/Curl/Curl.Console/CurlComposition.cs, Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6991 — Fix fitness finding EXT-237: `--odoh-proxy`/`--odoh-target` requests bypass a SOCKS proxy given with `-x`

## Goal

Finding EXT-237 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-237: `--odoh-proxy`/`--odoh-target` requests bypass a SOCKS proxy given with `-x`

- **Severity / confidence:** Medium, Confirmed.
- Repro: `curl --odoh-proxy http://127.0.0.1:P/proxy --odoh-target http://127.0.0.1:P -x socks5://127.0.0.1:PS http://www.example.test/`.
- Expected: requests go through the selected proxy (ADR-1546's rule). ADR-0904 has DoH requests choose a proxy for their own URL.
- Actual: `GET /.well-known/odohconfigs` reaches P directly, and the SOCKS log shows no connection to it.
- Source: `Extended/Features/ObliviousDoh/.../Http/ObliviousDohHttpClient.cs` and `ObliviousDohResolverHook.cs`.
- Acceptance: the SOCKS log shows the ODoH connections.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-237's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Cause confirmed by reading, nothing changed yet: `ObliviousDohResolverHook` builds its own `TcpConnector` with no proxy, `--preproxy` or proxy TLS settings. Plan: (1) let the resolver hook receive the `EndpointProxySelector`, by a default method on `IResolverHook` plus `ResolverHooks.Through(selector)`, set in `CurlComposition` (`CreateNetworkTransferDispatch` and the dialing runner) and `ExtensionHookActivation.HooksOf`; (2) in `ObliviousDohHttpClient` route each URL with `ProxiedEndpointRoute.For`, with `IgnoresInsecure` false or ODoH's documented `-k` stops working; (3) give the connector `preProxy` and a proxy TLS provider from the `Proxy*` fields of `ExtensionTlsTrust`; (4) a selector failure leaves names unresolved, with no direct connection. Keep curl's plain resolver inside that connector, so resolving the proxy's name cannot recurse. See BL-6987 (0b4549f4ba, ADR-1691).
- 2026-12-22: Fixed as planned (ADR-1701), in 5536223a1f. The host lends a resolver hook `ResolverHookServices`, whose selector picks a proxy for the configs GET and the query POST by each one's own URL; `--preproxy` and the `--proxy-*` trust settings apply, and a proxy that fails is never replaced by a direct connection.
- 2026-12-22: Measured on Windows with the built curl: the SOCKS listener was asked to connect to the target's port, the target's own listener saw no connection, and curl ended with exit 6. Not run on Linux; no code here depends on the platform. The old behaviour was seen only by taking the fix out, which fails two tests ("the target may not be dialled directly").
- 2026-12-22: Unit tests: ObliviousDoh 128, EncryptedDns 110, Extension.Abstractions 216, Curl.Console 3854, Curl.Api 1140, Conformance.Extended 1749, Extension.Composition 90, all passing. Gates: 0 failing members in the three libraries, `Curl.Console` and `Curl.Api`. The solution-wide build and test were not run in the lane, so that box is left to CI.
- 2026-12-22: `--dns-over-tls` ignores the proxy too, by reading; filed as BL-7094.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: d94065bf be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. Not started: the PC was rebooted. The cause and the plan are in Notes.
- 2026-12-22: Backlog -> Doing. Criteria at claim: d94065bf be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51153840884 (6589ce7658) passed build, fast tests and quality on Windows and build and tests on Linux. macOS is not yet run: no runner was free.
