---
id: BL-7200
title: Fix fitness findings EXT-271, EXT-276: --dpop proofs with the wrong method or URI, and a rejected POST sent twice
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dpop/Curl.Extension.Dpop.UnitLibrary, Extended/Features/Dpop/Curl.Extension.Dpop.UnitTests, Extended/Composition/Curl.Extension.Composition.UnitTests/DpopWithOAuth2OrderTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7200 — Fix fitness findings EXT-271, EXT-276: --dpop proofs with the wrong method or URI, and a rejected POST sent twice

## Goal

Findings EXT-271, EXT-276 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-271 [Medium] (new): DPoP proofs carry the wrong method or URI for `mcp`, `signalr`, `socketio` and `ws`

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Medium, Confirmed (Win, twice)
- **Area:** `--dpop`
- **Set-up:** An HTTP server on P that logs the request line and the decoded `DPoP` header. `key.pem` is an EC P-256 key.
- **Repro:** `curl --dpop key.pem mcp://127.0.0.1:P/m`, then the same with `signalr://127.0.0.1:P/hub`, `socketio://127.0.0.1:P/` and `ws://127.0.0.1:P/w`
- **Expected:** RFC 9449 section 4.2: `htm` is the request's method and `htu` is the HTTP target URI.
- **Actual:** A conforming server must reject every one of these. `http://` is correct, and ADR-1439 fixed only gRPC.

| Request sent | `htm` | `htu` |
|---|---|---|
| `POST /m` | `GET` | `mcp://127.0.0.1:P/m` |
| `POST /hub/negotiate?negotiateVersion=1` | `GET` | `signalr://127.0.0.1:P/hub` |
| `GET /socket.io/?EIO=4&transport=websocket` | `GET` (one earlier run: `POST`) | `socketio://127.0.0.1:P/` |
| `GET /w` | `GET` | `ws://127.0.0.1:P/w` |

- **Likely source:** `Extended/Features/Dpop/…/DpopTransferHook.cs` (`HttpSchemeOf`, `MethodOf`, `TargetUriOf`).
- **Acceptance:** `mcp` gives `POST` and `http://127.0.0.1:P/m`; `signalr` gives `POST` and `http://127.0.0.1:P/hub/negotiate`; `socketio` gives `GET` and `http://127.0.0.1:P/socket.io/`; `ws` gives `GET` and `http://127.0.0.1:P/w`.

### EXT-276 [Low] (new): `--dpop` sends a rejected POST twice when the error is not a nonce error

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Low, Confirmed (Win, repeated)
- **Area:** `--dpop`
- **Set-up:** An HTTP server on P that answers every POST with `400`, body `bad request`, and a new `DPoP-Nonce` header each time.
- **Repro:** `curl --dpop key.pem -d order=1 http://127.0.0.1:P/bad`
- **Expected:** One request. RFC 9449 sections 8 and 9 tie the retry to the `use_dpop_nonce` error; a `DPoP-Nonce` header alone only supplies the nonce for the next request.
- **Actual:** The server receives the POST twice. Without `--dpop` it receives it once.
- **Likely source:** The nonce retry condition in `Extended/Features/Dpop/…/DpopTransferHook.cs`.
- **Acceptance:** The repro sends one POST. A 401 with `WWW-Authenticate: DPoP error="use_dpop_nonce"` still causes one retry.

## Acceptance criteria

- [x] EXT-271's acceptance check holds on the platforms it names.
- [x] EXT-276's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: htm and htu came from curl's options and the typed URL except for gRPC; any 400 or 401 with a new DPoP-Nonce was retried.
- Fix and reasons: ADR-1832. mqtt5+ws and webtransport had the same defect and are fixed too.
- Two older tests refused with a nonce and no use_dpop_nonce demand; they now send the demand.
- Checked: 82 Dpop, 90 composition, 1751 extended conformance (1 skipped) tests; gates 100/100, 0 failing members; linux-x64 build in WSL against a socat server for mcp, signalr, socketio, ws, the plain 400 (one POST) and the 401 demand (two). mqtt5+ws and webtransport: unit tests only.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: ad30d5c3 9c298bb7 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
