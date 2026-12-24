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
completed: 2026-12-23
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

- [x] EXT-291's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the hook passed an empty field list to both flows and set no proxy on its connect target. It now sends the options' fields, connects through the transfer's proxy, and refuses by name, before connecting, what it cannot carry (ADR-1812).
- Measured end to end on Linux (the published `linux-x64` curl in WSL, a loopback Kestrel HTTP/2 server and CONNECT proxy, stopped afterwards): the first repro command reached the server with `Authorization`, `x-a`, `Cookie` and `User-Agent`; `--oauth2-bearer` sent `Bearer`; `-x` and `ALL_PROXY` naming a dead proxy gave exit 7 and the server saw no request; a live proxy carried `ws://` and `wss://` in a CONNECT tunnel; `-T`, `-c` and `--digest -u` gave exit 2; `h3` with a SOCKS proxy, as `-x` or `--preproxy`, gave exit 97.
- Not measured: an `h3` transfer end to end, through a proxy or not (unit tests only), and Windows end to end (this session was not permitted to run the built Windows binary; the unit tests ran there). The finding names Windows, so the first criterion stays unticked.
- Tests: WebSocketExtendedConnect 111, Extended conformance 1751, Composition 90, Console 3927, all passed. Gates: 0 failing members.
- Ordinary `ws://` sends no `Cookie` for `-b`, and that is right: the verified curl 8.24.0 from `Get-ReferenceCurl.ps1` sends none for `-b c=d` and sends the one `-H 'Cookie: c=d'` gives. No task filed. It was first measured with the recorder's default curl, 8.22.0, with the same result. No other result in BL-7164 to BL-7166 came from a reference curl.
- 2026-12-23, lane 6: the repro commands have not been run with a built Windows curl.exe; that waits for a decision on lanes running the built binary. A throwaway mock server is `handoff/web.cs` on branch `lane-work/lane-6` (`web <port> <log> h2`); its log lists the request fields.

- 2026-12-23, lane 1: run on Windows with the built curl (`dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj --`, commit 4e9692fbf4) against `web.cs` (from `lane-work/lane-6`) as `h2`. `-sS --ws-extended-connect h2 -u u:p -H 'X-A: b' -b c=d -A ag -d x ws://127.0.0.1:18661/ok` printed `hi`, exit 0, and the server log showed `Authorization: Basic dTpw`, `x-a: b`, `Cookie: c=d` and `User-Agent: ag`. With `-x http://127.0.0.1:1 -d x` and again with `ALL_PROXY=http://127.0.0.1:1` it failed with exit 7 and the server logged no request. With the Linux run above, the check holds on both.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 27175107 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
