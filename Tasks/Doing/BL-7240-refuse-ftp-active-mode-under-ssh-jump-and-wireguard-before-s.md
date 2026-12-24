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
completed:
---
# BL-7240 — Refuse FTP active mode under --ssh-jump and --wireguard before sending EPRT

## Goal

`ftp://` with `-P` under a tunnel fails with a message that names the options, and opens no local listener.

## Context

Found in BL-7160, which sends passive FTP data through the tunnel. Measured on 2026-12-23 on Windows with the fixed build and loopback servers; the released preview.30 does the same. `--ssh-jump ... -P 127.0.0.1 ftp://127.0.0.1:P/f` sends `EPRT |1|127.0.0.1|58398|`, naming a listener on this machine that a server behind the jump host cannot reach. The loopback server refused it (exit 30). A server that accepted it would connect outside the tunnel; that was not measured, and neither was `--wireguard`.

## Acceptance criteria

- [ ] With `-P` and `--ssh-jump` or `--wireguard`, curl exits non-zero with a message that names both options, and the server receives no `EPRT` or `PORT`.- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes
- Handoff 2026-12-23 17:25, before a reboot: the code is done and is not on work/dark-factory. It is on the branch lane-work/lane-7, rebased onto 3c97fb4ffc. There the 12 affected unit test projects build with -warnaserror and pass, and the end-to-end runs passed on Windows before that rebase. Untested: the newer work/dark-factory, which changes CurlComposition.cs, Curl.Engine and Curl.Networking. Next step: rebase onto it, run handoff/lane-7/after.ps1 through Invoke-HeavyCommand.ps1, then handoff/lane-7/tasks.ps1 with the three new commit ids (it writes the full notes, ticks the criteria and files two follow-ups), delete the notes line you are reading and handoff/, dedupe and push. Commit subject: fix(ftp): BL-7240 (ADR-1829).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 53b2d41e.
