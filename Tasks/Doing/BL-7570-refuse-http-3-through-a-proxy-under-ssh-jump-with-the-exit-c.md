---
id: BL-7570
title: Refuse HTTP/3 through a proxy under --ssh-jump with the exit code its help promises
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/SshJump, Documentation/Planning/Decisions, Transfer/Networking]
requirement: none
created: 2026-12-28
completed:
---
# BL-7570 — Refuse HTTP/3 through a proxy under --ssh-jump with the exit code its help promises

## Goal

HTTP/3 through a proxy under `--ssh-jump` ends with exit 4 and a message naming the option, as ADR-2027 and the help say, and ADR-1814 no longer contradicts ADR-2027.

## Context

Truthfulness auditor of audit 20261228-151006, findings 2 and 3. Keys:
- `truthfulness:Documentation/Planning/Decisions/ADR-2027-socks-and-connect-proxies-run-through-the-tunnel.md:http3-through-a-proxy-exit:stale-adr`
- `truthfulness:Documentation/Planning/Decisions/ADR-1814-ssh-jump-and-wireguard-refuse-a-socks-proxy-or-connect-tunnel.md:proxy-refusal:stale-adr`

ADR-2027 and the `--ssh-jump` description say exit 4. SshJumpConnector does not override ConnectMultiplexedAsync, so the default answers exit 7, and `-x socks5h://` gives exit 3. WireGuardConnector already answers NotBuiltIn. ADR-1814 still says every proxied target is refused with exit 7.

## Acceptance criteria

- [ ] HTTP/3 through an HTTP and through a SOCKS proxy under `--ssh-jump` ends with exit 4 and a message naming the option; a test pins each. If another answer proves right, the ADR and the help say that instead, and Notes say why.
- [ ] `--help`, `--ai-help` and ADR-2027 agree with the code.
- [ ] ADR-1814 and its row in the Decisions README say what ADR-2027 replaced.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 7fc53b54 fd0842ce 23eb0ad3 c271975f efc6e1b7.
