---
id: BL-6626
title: Fix fitness finding STD-394: -v prints an obsolete-folded response header as two lines; curl prints it joined
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd394Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6626 â€” Fix fitness finding STD-394: -v prints an obsolete-folded response header as two lines; curl prints it joined

## Goal

STD-394 from the outside fitness review of 2026-12-10T1200 no longer reproduces: -v prints an obsolete-folded response header as two lines; curl prints it joined. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-394`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP headers, CONNECT replies · **Platforms:** Windows, Linux
- **Mock:** answers `HTTP/1.1 200 OK\r\nX-A: 1\r\n folded\r\nContent-Length: 2\r\n\r\nok`. Proxy variant answers CONNECT with `HTTP/1.1 200 OK\r\nX: a\r\n b\r\n\r\n`.
- **Repro:** `curl -v -sS -o out http://127.0.0.1:P/hdr` and `curl -v -sS -p -x http://127.0.0.1:PX http://hdrfold.example/echo -o out`
- **Expected** (System32, byo-curl 8.23.0): `< X-A: 1 folded` (and `< X: a b`).
- **Actual:** `< X-A: 1` then `<  folded` on its own line. `-D`, `-i`, `%header{x-a}` and `%{header_json}` already match curl.
- **Likely location:** the verbose header writer in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs` and `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs`: write the unfolded header to `-v` as `-D` already does.
- **Acceptance check:** both repros show a single `< X-A: 1 folded` / `< X: a b` line.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both repros show a single `< X-A: 1 folded` / `< X: a b` line.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd394Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: HttpResponseHeadReader reported each line of a folded header to the events on its own, and ConnectTunnelVerboseLines did the same for a CONNECT reply, so -v printed '< X-A: 1' and '<  folded'. Fix: both now report one joined line (continuation blanks cut to one space), measured with curl 8.22.0 ('< X-A: 1 folded', '< X-B: p q r'). Per-line trace hooks (LineReporting/LineReported) still see raw lines. Tests: FitnessStd394Tests and ConnectTunnelVerboseLinesTests; the old folded Set-Cookie test expectation was updated.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 109c1ecb ba163710 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Folded response headers print as one -v line
