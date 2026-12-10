---
id: BL-6639
title: Fix fitness finding STD-409: Windows -v host-name lines name the first SAN instead of the matched one, and omit curl's "did not match" and IP lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd409Tests.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6639 â€” Fix fitness finding STD-409: Windows -v host-name lines name the first SAN instead of the matched one, and omit curl's "did not match" and IP lines

## Goal

STD-409 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows -v host-name lines name the first SAN instead of the matched one, and omit curl's "did not match" and IP lines. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-409`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (`-v` text) · **Confidence:** Confirmed · **Area:** TLS verbose output · **Platforms:** Windows
- **Server certificate:** SAN `DNS:a.example, DNS:*.b.example, DNS:localhost, IP:127.0.0.1`, served by `openssl s_server`.
- **Repro:** `curl -sv -o NUL --cacert root.pem https://localhost:P/`; `https://127.0.0.1:P/`; `--resolve x.b.example:P:127.0.0.1 https://x.b.example:P/`; `--resolve cn.example:P:127.0.0.1 https://cn.example:P/` (fails).
- **Expected** (System32 curl 8.23.0): `schannel: connection hostname (localhost) did not match against certificate name (a.example)`, the same for `(*.b.example)`, then `… validated against certificate name (localhost)`; for an IP host `schannel: connection hostname (127.0.0.1) matched cert's IP address!`; on a failed match one "did not match" line per name before `CertGetNameString() failed to match …`.
- **Actual:** one `… validated against certificate name (a.example)` (always the first DNS SAN), the same for IP hosts, and no "did not match" lines on failure.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs` (`HostNameLines`/`Lines` use `GetNameInfo(DnsName)` and emit nothing for failed handshakes).
- **Acceptance check:** the four repros print curl's lines exactly.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the four repros print curl's lines exactly.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd409Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 079a8dfd 575fdf9b 06ae493a efc6e1b7.
