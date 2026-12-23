---
id: BL-6995
title: Fix fitness finding EXT-264: `--ssl-reqd` is ignored by plaintext extended schemes
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsProtocolHandler.cs, Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitLibrary/Client/RedisProtocolHandler.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompProtocolHandler.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ProtocolHandler.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ProtocolHandler.cs, Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Client/Mqtt5ProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6995 — Fix fitness finding EXT-264: `--ssl-reqd` is ignored by plaintext extended schemes

## Goal

Finding EXT-264 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-264: `--ssl-reqd` is ignored by plaintext extended schemes

- **Severity / confidence:** Low, Confirmed. The TLS schemes are the documented way to get TLS, but the option gives false assurance.
- **Area / platform:** nats, redis, stomp, amqp, amqp1, mqtt5. Windows and Linux, 2x each.
- **Set-up:** plaintext servers. The nats, redis, stomp, amqp and amqp1 runs all sent a password.
- **Repro:** `curl -sS --ssl-reqd -u bob:bpw nats://127.0.0.1:P/a -d x`
- **Expected:** exit 64 before credentials are sent, as `xmpp://` does with `--ssl-reqd` when the server offers no TLS.
- **Actual:** exit 0. The login and data go over the unencrypted connection with no warning.
- **Acceptance check:** exit 64 and no credentials on the wire, or help text saying the option does not apply to these schemes.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-264's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced by reading the handlers: none of the cleartext extension schemes read `SslLevel`; the new tests pin the fix. Commit `fix(extensions): BL-6995 ...`.
- Cause: only `xmpp://` honoured `--ssl-reqd`. Fixed with the shared `SslRequiredRefusal` (ADR-1704) in nats, redis, stomp, amqp, amqp1, mqtt5 (and mqtt5+ws), kafka, coap, grpc, mcp, signalr and socketio; `nats://` upgrades when the server's INFO offers TLS.
- `smb://` is left as curl 8.22.0 behaved (ADR-1704). HTTPS schemes pointed at an `http://` endpoint, `dns://` and plugin schemes: BL-7105 (read, not measured).
- Gates: measured from each changed library's own UnitTests only (17 changed library files, 1085 lines, no uncovered line or partial branch, complexity at most 10); the full Measure-CodeQuality run over every consuming test project was stopped for a reboot and is left to CI's quality job.
- 2026-12-22: CI run 51168249836 (18a2f634ab): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: efb5667d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51168249836 (18a2f634ab) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
