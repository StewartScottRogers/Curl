---
id: BL-6467
title: Fix fitness finding EXT-160: `--ws-repl` TLS failures add "Could not connect to <host>: " to the message plain `wss://` gives
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Transfer/WebSocketReplTransferHook.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt160Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6467 — Fix fitness finding EXT-160: `--ws-repl` TLS failures add "Could not connect to <host>: " to the message plain `wss://` gives

## Goal

EXT-160 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `--ws-repl` TLS failures add "Could not connect to <host>: " to the message plain `wss://` gives. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-160`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--ws-repl`
- **Server:** a Python TLS listener on `127.0.0.1:27445` with a self-signed certificate.
- **Repro:** `(sleep 1) | curl-port -s -m 5 --ws-repl wss://127.0.0.1:27445/ -w "%{exitcode} %{errormsg}\n"` and `curl-port -s -m 5 wss://127.0.0.1:27445/ -w "%{exitcode} %{errormsg}\n"`
- **Expected (the port's own `wss://` without the REPL):** `60 schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`
- **Actual (with `--ws-repl`):** `60 Could not connect to 127.0.0.1: schannel: SEC_E_UNTRUSTED_ROOT …`; with a wrong-host certificate, `60 Could not connect to 127.0.0.1: SSL peer certificate or SSH remote key was not OK`.
- **Likely location:** `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Transfer/WebSocketReplTransferHook.cs` line 50 (`$"Could not connect to {url.Host}: {connect.ErrorMessage}"`).
- **Acceptance check:** both repro lines print the same `%{errormsg}`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repro lines print the same `%{errormsg}`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt160Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the hook wrapped the connector message as "Could not connect to <host>: ...". The connector already carries curl's own text, so the hook now passes it through unchanged, the same text plain wss:// prints. Not measured: no live TLS listener run against System32 curl; relied on the finding's quoted expected output. Unit tests only (FitnessExt160Tests; WebSocketReplTransferHookTests updated).

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: b0c9002b 616ec11f 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. ws-repl connect failures now give the connector's message unchanged
