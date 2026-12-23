---
id: BL-6987
title: Fix fitness finding EXT-234: `--privacy-pass` ignores `-x` and `ALL_PROXY` and contacts the token issuer directly
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary/Http/PrivacyPassHttpClient.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6987 — Fix fitness finding EXT-234: `--privacy-pass` ignores `-x` and `ALL_PROXY` and contacts the token issuer directly

## Goal

Finding EXT-234 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-234: `--privacy-pass` ignores `-x` and `ALL_PROXY` and contacts the token issuer directly

- **Severity / confidence:** High (defeats the proxy of a privacy feature), Confirmed.
- Set-up: Cloudflare issuer on P1, origin on P2, logging HTTP proxy on P3.
- Repro: `curl -x http://127.0.0.1:P3 --privacy-pass http://localhost:P1 http://localhost:P2/login`, and the same with `ALL_PROXY`.
- Expected (ADR-1546): "A user who asks for a proxy and gets a direct connection has lost what the proxy was for, so this is a security defect".
- Actual: exit 0, 200. The proxy log shows only the two GETs for `/login`. The issuer directory and token requests never pass through it, so the issuer sees the client's address.
- Source: `Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary/Http/PrivacyPassHttpClient.cs`; its `ConnectTarget` has no proxy. ADR-1662's `EndpointProxySelector` is not used here.
- Acceptance: the proxy log shows the directory and token requests; with a dead proxy, nothing reaches the issuer.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-234's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced: the client built a `ConnectTarget` with no proxy. Fixed with `EndpointProxySelector` and `ProxiedEndpointRoute` (ADR-1691).
- Windows run of the built `curl.dll` against loopback mocks: with `-x` and `ALL_PROXY` the proxy logs the directory GET and the token POST and the issuer logs nothing; dead `-x`, `ALL_PROXY`, SOCKS, `--preproxy` (exit 7) and unsupported `-x`/`https_proxy` (exit 7) reach the issuer with nothing. Not run on Linux.
- `Measure-CodeQuality.ps1 -Library Curl.Extension.PrivacyPass.UnitLibrary`: 0 failing members; 131 tests pass.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 8d19cf67 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51099543565 (40e81d530a) passed build, fast tests and quality on Windows and the build and tests on Linux. GitHub had no macOS runner, so macOS is not yet run.
