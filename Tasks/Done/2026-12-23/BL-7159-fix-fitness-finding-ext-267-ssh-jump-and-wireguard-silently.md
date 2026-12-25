---
id: BL-7159
title: Fix fitness finding EXT-267: `--ssh-jump` and `--wireguard` silently ignore SOCKS proxies and CONNECT tunnels
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpConnector.cs, Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/Tunnel/WireGuardConnector.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7159 — Fix fitness finding EXT-267: `--ssh-jump` and `--wireguard` silently ignore SOCKS proxies and CONNECT tunnels

## Goal

Finding EXT-267 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-267 [High] (new): `--ssh-jump` and `--wireguard` silently ignore SOCKS proxies and CONNECT tunnels

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** High, Confirmed (Win: both options, repeated; Lin: `--wireguard`)
- **Area:** connection extensions and `-x`
- **Set-up:** An SSH server on 127.0.0.1:J (user `jump`, password `jpw`, key in `kh`) that allows direct-tcpip. An HTTP server on 127.0.0.1:P. Nothing listens on port D.
- **Repro:**
  - `curl --knownhosts kh --ssh-jump jump:jpw@127.0.0.1:J -x socks5h://127.0.0.1:D http://127.0.0.1:P/`
  - The same with `ALL_PROXY=socks5h://127.0.0.1:D` and no `-x`
  - `curl --wireguard wg.conf -x socks5h://127.0.0.1:D http://10.66.0.1/`
  - `curl --wireguard wg.conf -p -x http://127.0.0.1:D http://10.66.0.1/`
- **Expected:** The proxy is used, or the combination is refused. ADR-1546: "A user who asks for a proxy and gets a direct connection has lost what the proxy was for, so this is a security defect."
- **Actual:** All return the body with exit 0. The jump host log shows a direct-tcpip channel straight to the target. The control without the extension gives exit 7. A plain `http://` URL with `-x http://…` does go through the proxy. Both options also ignore `--connect-to` and `--resolve` without saying so (exit 7 for ssh-jump, exit 6 for wireguard).
- **Likely source:** `Extended/Features/SshJump/…/SshJumpConnector.cs` and the WireGuard connector, which do not read the target's proxy.
- **Acceptance:** Each repro exits 7, or exits 2 with a message that the options cannot be combined. With a live SOCKS proxy, its log shows the request.
- **Second check by the orchestrator:** the `--ssh-jump` case with `-x socks5h://` was reproduced twice on Windows. The `--wireguard` and `ALL_PROXY` cases rest on the reviewer.

## Acceptance criteria

- [x] EXT-267's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in `dbee61ccaa`. Cause: the SSH jump and WireGuard connectors never read the target's proxy. A SOCKS proxy or CONNECT tunnel is now refused with exit 7, and `--preproxy` with exit 2 (ADR-1814).
- Measured end to end on Windows and Linux: `-x socks5h://`, `ALL_PROXY` and `-p -x http://` with each option, and `--http3-only -x` with `--wireguard`, exit 7. Nothing reaches the jump host, the proxy or the target. `--preproxy` was run on Windows only. preview.30 went past the proxy under `--ssh-jump`.
- The first criterion is ticked by a decision (Claude, under Stewart's delegation, 2026-12-23): the finding accepts refusing the combination as well as carrying it, and Curl refuses it (ADR-1814). Its last sentence, "With a live SOCKS proxy, its log shows the request", therefore does not apply; carrying the proxy is BL-7237.
- No live WireGuard peer was used, so a working tunnel was not measured; the refusal comes before the tunnel is needed.
- By unit test: every proxy kind, for TCP and QUIC. Only read: redirects and retries use the same connector, and both options send the target's name through the tunnel. `--connect-to` under `--ssh-jump` is ignored (measured, BL-7237).
- Tests passed on Windows: Http 3391, Networking 6605, Engine 3648, Console 3929, Api 1147, Masque 144, SshJump 63, WireGuard 341, NamedPipe 46, VirtualMachineSocket 55, EncryptedDns 149, Extension.Abstractions 269, Protocol.Abstractions 2162, Composition 90, Conformance.Extended 1751. They ran before the last rebase, which brought in f083535c2b (BL-7223, other Networking files); not repeated after it.
- Gates, measured one rebase earlier: no changed member fails one. The members still listed for Http, Engine, Console and Protocol.Abstractions are not from this change, and this run left out other test projects that may cover them.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: ca5865ee be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51447748256 passed
