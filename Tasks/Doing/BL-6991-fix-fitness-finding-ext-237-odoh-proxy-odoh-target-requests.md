---
id: BL-6991
title: Fix fitness finding EXT-237: `--odoh-proxy`/`--odoh-target` requests bypass a SOCKS proxy given with `-x`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/Http/ObliviousDohHttpClient.cs, Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/ObliviousDohResolverHook.cs]
requirement: none
created: 2026-12-21
completed:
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

- [ ] EXT-237's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Cause confirmed by reading, nothing changed yet: `ObliviousDohResolverHook` builds its own `TcpConnector` with no proxy, `--preproxy` or proxy TLS settings. Plan: (1) let the resolver hook receive the `EndpointProxySelector`, by a default method on `IResolverHook` plus `ResolverHooks.Through(selector)`, set in `CurlComposition` (`CreateNetworkTransferDispatch` and the dialing runner) and `ExtensionHookActivation.HooksOf`; (2) in `ObliviousDohHttpClient` route each URL with `ProxiedEndpointRoute.For`, with `IgnoresInsecure` false or ODoH's documented `-k` stops working; (3) give the connector `preProxy` and a proxy TLS provider from the `Proxy*` fields of `ExtensionTlsTrust`; (4) a selector failure leaves names unresolved, with no direct connection. Keep curl's plain resolver inside that connector, so resolving the proxy's name cannot recurse. See BL-6987 (0b4549f4ba, ADR-1691).

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: d94065bf be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. Not started: the PC was rebooted. The cause and the plan are in Notes.
- 2026-12-22: Backlog -> Doing. Criteria at claim: d94065bf be179a8f 06ae493a c271975f efc6e1b7.
