---
id: BL-6992
title: Fix fitness finding EXT-238: `--ohttp-relay` picks its proxy by the hidden target's URL, not the relay's
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitLibrary/Relay/ObliviousHttpTransferHook.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6992 — Fix fitness finding EXT-238: `--ohttp-relay` picks its proxy by the hidden target's URL, not the relay's

## Goal

Finding EXT-238 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-238: `--ohttp-relay` picks its proxy by the hidden target's URL, not the relay's

- **Severity / confidence:** Medium, Confirmed.
- Repro: relay at `http://127.0.0.1:PR/`, key file `k.bin`, logging proxy `PX`.
  - a. `http_proxy=http://127.0.0.1:PX curl --ohttp-relay http://127.0.0.1:PR/ --ohttp-keys k.bin https://target/a`
  - b. `NO_PROXY=127.0.0.1 http_proxy=http://127.0.0.1:PX curl --ohttp-relay http://127.0.0.1:PR/ --ohttp-keys k.bin http://target/a`
- Expected (ADR-1662): "curl itself picks a proxy for each URL it fetches by that URL's scheme"; `NO_PROXY` is matched against the endpoint's host.
- Actual: in a the relay is contacted directly, bypassing `http_proxy`. In b the relay request goes through the proxy although `NO_PROXY` names it. With `https_proxy` set and an https target, the http relay request goes through `https_proxy`.
- Source: `ObliviousHttpTransferHook`.
- Acceptance: a appears in the proxy log; b does not.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] EXT-238's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Not started. From BL-6987's lane, by reading only: use the same `EndpointProxySelector`, applied to the relay URL and the gateway key fetch. These go through curl's handler with the target's proxy, so the request context's proxy must be replaced rather than a route built.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 9c045c56 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. Not started: the PC was rebooted.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 9c045c56 be179a8f 06ae493a c271975f efc6e1b7.
