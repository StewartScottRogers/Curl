---
id: BL-6612
title: Fix fitness finding STD-390: --connect-to written with a Unicode host no longer matches a URL with the same Unicode host (regression from the STD-379 fix)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6612 â€” Fix fitness finding STD-390: --connect-to written with a Unicode host no longer matches a URL with the same Unicode host (regression from the STD-379 fix)

## Goal

STD-390 from the outside fitness review of 2026-12-10T1200 no longer reproduces: --connect-to written with a Unicode host no longer matches a URL with the same Unicode host (regression from the STD-379 fix). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-390`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** HTTP, `--connect-to` · **Platforms:** Windows, Linux
- **Repro** (any HTTP server on `127.0.0.1:P`):
  `curl -sS -m 5 -o out -w "%{http_code} %{exitcode}\n" --connect-to "bücher.example::127.0.0.1:P" http://bücher.example/echo`
  (the entry `bücher.example:80:127.0.0.1:P` behaves the same).
- **Expected** (System32 curl 8.23.0 and curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`): `200 0`; the server receives `Host: xn--bcher-kva.example`.
- **Actual:** `curl: (6) Could not resolve host: xn--bcher-kva.example`, prints `000 6`. These cases still match curl: punycode entry with a Unicode URL gives 200; Unicode entry with a punycode URL gives exit 6; `BÜCHER.example` entry gives exit 6.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs`, `IdnFormWhenAlsoUnicode` (commit 29f7d870a). The requested host already arrives in punycode, so `Ascii.IsValid(requested)` is true for a Unicode URL and the Unicode entry is compared raw. Pass the host as the user wrote it, or carry a flag that it was Unicode.
- **Acceptance check:** the repro prints `200 0` on Windows and Linux, and `--connect-to "bücher.example::127.0.0.1:P" http://xn--bcher-kva.example/` still exits 6.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `200 0` on Windows and Linux, and `--connect-to "bücher.example::127.0.0.1:P" http://xn--bcher-kva.example/` still exits 6.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: since STD-379 the entry was compared as written against the connection host, which is always punycode, so a Unicode entry never matched a Unicode URL. Fix: `ConnectToMappings.Map(host, port, typedHost)` matches against the URL host as typed (`ConnectTarget.TlsDisplayHost`, set only when the name was converted); `ConnectionPoolKey` and `TcpConnector` pass it. A punycode URL has no typed host, so a Unicode entry still does not match it (exit 6). Tests: `FitnessStd390Tests`. UdpDatagramConnector has no typed host and is unchanged. No ADR: restores measured behaviour.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: e6d8e80d 5c3420e8 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Unicode --connect-to entry matches Unicode URL again via typed host
