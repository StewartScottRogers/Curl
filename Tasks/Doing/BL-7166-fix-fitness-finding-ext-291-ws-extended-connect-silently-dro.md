---
id: BL-7166
title: Fix fitness finding EXT-291: `--ws-extended-connect` silently drops `-u`, `-H`, `-b`, `-A` and the bearer token, and connects around `-x`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketExtendedConnect/Curl.Extension.WebSocketExtendedConnect.UnitLibrary/Option/ExtendedConnectTransferHook.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7166 — Fix fitness finding EXT-291: `--ws-extended-connect` silently drops `-u`, `-H`, `-b`, `-A` and the bearer token, and connects around `-x`

## Goal

Finding EXT-291 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states. High whatever its severity, because the review lists it as a security blocker.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-291 [Medium] (new): `--ws-extended-connect` silently drops `-u`, `-H`, `-b`, `-A` and the bearer token, and connects around `-x`

- **Severity / confidence:** Medium, Confirmed. **Platforms:** Windows. The Linux run lacked Node, but the source is shared.
- **Set-up:** Node `http2` server with `enableConnectProtocol: true`, echoing WebSocket frames and logging request headers.
- **Repro:**
  - `curl -sS --ws-extended-connect h2 -u u:p -H 'X-A: b' -b c=d -A ag -d x ws://127.0.0.1:P/ok`
  - `curl -sS --ws-extended-connect h2 -x http://127.0.0.1:1 -d x ws://127.0.0.1:P/ok`
- **Expected:** the headers are sent, or an error names the option. For the proxy: used, or refused, as the plugin protocol does (exit 97). ADR-1111 lists proxies as left out and says the option "fails rather than downgrading". The help says nothing.
- **Actual:**
  - The server sees only `:method`, `:protocol`, `:scheme`, `:path`, `:authority` and `sec-websocket-version`.
  - With the dead proxy the transfer succeeds directly, exit 0. `ALL_PROXY` is ignored too. A user relying on a proxy exposes their address without warning.
  - `--oauth2-bearer` and `-T` are also ignored without a message.
- **Likely source:** `ExtendedConnectTransferHook.OpenOverHttp2Async` and `OpenOverHttp3Async` pass an empty header list `[]`. `TargetOf` sets no proxy.
- **Acceptance:** the server log shows `authorization`, `x-a`, `cookie` and `user-agent`. The proxy command exits non-zero without contacting the server.

## Acceptance criteria

- [ ] EXT-291's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 27175107 be179a8f 06ae493a c271975f efc6e1b7.
