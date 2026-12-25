---
id: BL-7240
title: Refuse FTP active mode under --ssh-jump and --wireguard before sending EPRT
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineExtensionHooks.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedCurlEngine.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IConnectionListener.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/, Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpExtension.cs, Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/WireGuardExtension.cs, Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs, Hosts/Curl/Curl.Console/CurlComposition.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7240 — Refuse FTP active mode under --ssh-jump and --wireguard before sending EPRT

## Goal

`ftp://` with `-P` under a tunnel fails with a message that names the options, and opens no local listener.

## Context

Found in BL-7160, which sends passive FTP data through the tunnel. Measured on 2026-12-23 on Windows with the fixed build and loopback servers; the released preview.30 does the same. `--ssh-jump ... -P 127.0.0.1 ftp://127.0.0.1:P/f` sends `EPRT |1|127.0.0.1|58398|`, naming a listener on this machine that a server behind the jump host cannot reach. The loopback server refused it (exit 30). A server that accepted it would connect outside the tunnel; that was not measured, and neither was `--wireguard`.

## Acceptance criteria

- [x] With `-P` and `--ssh-jump` or `--wireguard`, curl exits non-zero with a message that names both options, and the server receives no `EPRT` or `PORT`.
- [x] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in 10d05636be (ADR-1829). Under a tunnel the FTP listener refuses before it listens, so no `EPRT` or `PORT` is sent.
- Measured: `--ssh-jump` and `--wireguard` with `-P 127.0.0.1` end with exit 30 and `--ssh-jump cannot be used with --ftp-port (-P): the server would have to connect back outside the tunnel` (or `--wireguard`); the server log stops at `PWD`. preview.30 sent `EPRT |1|127.0.0.1|51691|`. Passive mode still works under both.
- End to end on Windows, against loopback servers, an SSH server and a WireGuard peer built from the test code, rerun after the rebase. Not run on Linux.
- Gates: every member this task changed is at 100% line and branch coverage, complexity at most 10, CRAP at most 30. Measured in Curl.Api, Curl.Console, Curl.Engine, Extension.Abstractions, SshJump, WireGuard, Ftp and Protocol.Abstractions (there the script also lists two members in files this task did not touch).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 53b2d41e.
- 2026-12-23: Doing -> Backlog. Put each acceptance criterion on its own line; text unchanged, then reclaimed.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 81131fc2 444116a5 c271975f.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
