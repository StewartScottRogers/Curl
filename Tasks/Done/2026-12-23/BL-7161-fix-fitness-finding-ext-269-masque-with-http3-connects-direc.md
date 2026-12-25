---
id: BL-7161
title: Fix fitness finding EXT-269: `--masque` with `--http3` connects directly to the target when the proxy refuses or is slow
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueConnectionHook.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7161 — Fix fitness finding EXT-269: `--masque` with `--http3` connects directly to the target when the proxy refuses or is slow

## Goal

Finding EXT-269 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-269 [High] (new): `--masque` with `--http3` connects directly to the target when the proxy refuses or is slow

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** High, Confirmed (Win: three ways; Lin: refusal and closed connection, twice each)
- **Area:** `--masque`
- **Set-up:** An HTTPS server for HTTP/2 and HTTP/3 on localhost:P. A TLS server on localhost:M that answers every request with `407`.
- **Repro:** `curl --cacert ca.pem --http3 --masque "https://localhost:M/m?h={target_host}&p={target_port}" https://localhost:P/x -w '%{http_code} v%{http_version}'`
- **Expected:** Exit 7, as `--http3-only` gives: `MASQUE proxy refused the connect-udp upgrade with status 407`. Help: "CONNECT-UDP hands the proxy the target's host name to resolve, so the local resolver never sees it." ADR-1546 calls a direct connection despite a requested proxy a security defect.
- **Actual:** `200 v2`, exit 0, no warning. The connection is direct TCP and the local resolver receives the target's name. A proxy that takes 2 seconds to answer has the same effect. Without `--http3`, `--masque` is ignored for an https URL. ADR-1153 records that TCP stays direct, but the help does not.
- **Likely source:** `Extended/Features/Masque/…/Tunnel/MasqueConnectionHook.cs`, which leaves the stream connector direct, together with the HTTP/3 to HTTP/2 race.
- **Acceptance:** The repro exits 7 and the target sees no TCP connection. The help states what happens to TCP transfers.
- **Second check by the orchestrator:** the refusing-proxy case was reproduced on Windows and Linux, with `--http3-only` as the control. The slow-proxy case rests on the reviewer.

## Acceptance criteria

- [x] EXT-269's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in `5dbd98cf36`. Cause: `MasqueConnectionHook` left curl's TCP connector in place, so the `--http3` race, and any transfer without HTTP/3, reached the target directly. `--masque` now opens no TCP connection (ADR-1813), and the proxy's refusal is what curl reports.
- Measured end to end on Windows (built binary) and Linux (self-contained x64 build in WSL) against loopback servers; preview.30 gave 200 directly on Windows. A 407, a proxy that waits 2 seconds, `--http3-only`, no listener, no `--http3`, and `-x` beside `--masque` all exit 7, and the target logs no connection. On Windows also `--next` after a direct group: that connection is not reused.
- By unit test: the race in both orders, the refusal before a socket or lookup, and that a pooled connection of another group is not reused.
- Only read: redirects to `http://` and retries use the same connector. The MASQUE proxy itself is dialled as before.
- Not measured: a transfer through a MASQUE proxy that accepts, with this build; the Masque unit tests cover it.
- Tests passed on Windows: Http 3391, Networking 6605, Engine 3648, Console 3929, Api 1147, Masque 144, SshJump 63, WireGuard 341, NamedPipe 46, VirtualMachineSocket 55, EncryptedDns 149, Extension.Abstractions 269, Protocol.Abstractions 2162, Composition 90, Conformance.Extended 1751. They ran before the last rebase, which brought in f083535c2b (BL-7223, other Networking files); not repeated after it.
- Gates, measured one rebase earlier: no changed member fails one. The members still listed for Http, Engine, Console and Protocol.Abstractions are not from this change, and this run left out other test projects that may cover them.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 501c13b1 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51447748256 passed
