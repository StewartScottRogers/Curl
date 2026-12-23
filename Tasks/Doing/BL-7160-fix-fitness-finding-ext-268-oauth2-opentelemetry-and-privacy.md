---
id: BL-7160
title: Fix fitness finding EXT-268: OAuth2, OpenTelemetry and Privacy Pass requests bypass `--ssh-jump` and `--wireguard`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/TransferHookServices.cs, Hosts/Curl/Curl.Console/CurlComposition.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7160 — Fix fitness finding EXT-268: OAuth2, OpenTelemetry and Privacy Pass requests bypass `--ssh-jump` and `--wireguard`

## Goal

Finding EXT-268 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-268 [High] (new): OAuth2, OpenTelemetry and Privacy Pass requests bypass `--ssh-jump` and `--wireguard`

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** High, Confirmed (Win, repeated)
- **Area:** transfer hooks combined with connection extensions
- **Set-up:** The SSH jump server on J as in the repro below. An HTTP server on P1 answering `POST /token` with `{"access_token":"T","token_type":"Bearer","expires_in":3600}`. An HTTP server on P2.
- **Repro:** `curl --knownhosts kh --ssh-jump jump:jpw@127.0.0.1:J --oauth2-client-credentials http://127.0.0.1:P1/token --oauth2-client-id c --oauth2-client-secret S3 --oauth2-token-cache dir http://127.0.0.1:P2/res`
- **Expected:** Both connections go through the jump host. Help: "Reaches every server through an SSH jump host's direct-tcpip channel", and for WireGuard "Runs every transfer through a user-space WireGuard tunnel".
- **Actual:** Exit 0. P1 receives `POST /token` with the client secret, but the jump host log shows only a channel to P2. With `--wireguard`, an address outside `AllowedIPs` still received the token and `--otel-endpoint` POSTs, while a transfer to that address is refused with exit 7. The Privacy Pass issuer request is also direct. The client's address and secret go outside the tunnel, and an identity provider behind the jump host cannot be reached.
- **Likely source:** The connector handed to transfer hooks (`TransferHookServices`, built in `Hosts/Curl/Curl.Console/CurlComposition.cs`, `ExtensionHandlerHooksOf`) is not wrapped by the active connection hook.
- **Acceptance:** The jump host log shows channels to both P1 and P2. With `--wireguard` and a token endpoint outside `AllowedIPs`, curl exits 7 and nothing reaches that endpoint directly.
- **Second check by the orchestrator:** the `--oauth2-client-credentials` with `--ssh-jump` case was reproduced twice on Windows. The `--wireguard`, `--otel-endpoint` and Privacy Pass cases rest on the reviewer.

## Acceptance criteria

- [ ] EXT-268's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d9a87272 be179a8f 06ae493a c271975f efc6e1b7.
