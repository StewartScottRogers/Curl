---
id: BL-6554
title: Fix fitness finding STD-368: Gopher keeps percent-encoded dot segments (%2e%2e) that curl removes, so the server receives a different selector
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitLibrary/GopherSelector.cs, Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitTests/FitnessStd368Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6554 — Fix fitness finding STD-368: Gopher keeps percent-encoded dot segments (%2e%2e) that curl removes, so the server receives a different selector

## Goal

STD-368 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Gopher keeps percent-encoded dot segments (%2e%2e) that curl removes, so the server receives a different selector. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-368`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent wrong request; a `..` path reaches the server where curl resolves it) · **Confidence:** Confirmed (Windows, 14 URLs, twice; Linux once) · **Area:** gopher and gophers (shared `GopherSelector`)
- **Mock** (`sel.py`, logs the selector it receives; run `python sel.py <port>`):
  ```python
  import socket,sys
  s=socket.socket(); s.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1); s.bind(('127.0.0.1',int(sys.argv[1]))); s.listen(5)
  while True:
      c,_=s.accept(); c.settimeout(2); d=b''
      while not d.endswith(b'\r\n'):
          x=c.recv(4096)
          if not x: break
          d+=x
      print(repr(d),flush=True); c.sendall(b'ok\r\n'); c.close()
  ```
- **Repro:** `curl -sS -m 3 "gopher://127.0.0.1:<port>/1/a/%2e%2e/b"`; also `/1/%2e%2e/`, `/1/a/.%2e/b`, `/1/a/%2e./b`, `/1/a/b/%2e%2e` and `/1/%2E%2e/%2e/x`.
- **Expected (System32 8.23.0, Git for Windows 8.22.0, WSL 8.18.0 and byo-curl 8.23.0 all agree):** the mock logs `/b\r\n`; `\r\n` for `/1/%2e%2e/`; `/b\r\n` for both `.%2e` and `%2e.`; `/a/\r\n` for `/1/a/b/%2e%2e`; `\r\n` for `/1/%2E%2e/%2e/x`.
- **Actual (.NET, Windows and Linux, exit 0 each):** `/a/../b\r\n`, `/../\r\n`, `/a/../b\r\n`, `/a/b/..\r\n`, `/.././x\r\n`. `%{url_effective}` shows the normalised `gopher://…/1/b`, which is not what was sent. Against the real Gophernicus server (`curlreview/gopher:1`), `gopher://<host>/1/%2e%2e/` returns the root menu (129 bytes) to curl but `Error: Access denied! Refusing to serve out dotfiles` (54 bytes) to the port. Literal dots, `--path-as-is`, HTTP and FTP already match curl.
- **Likely location:** `Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitLibrary/GopherSelector.cs`, `ReadPathAndQuery` / `RemoveDotSegments`. Its documentation says "Only literal dots count; `%2e` is left for the decoder" and cites curl 8.21.0 (CGR-105); every reference curl tested treats `%2e`/`%2E` as a dot when removing dot segments.
- **Acceptance check:** `curl -sS "gopher://127.0.0.1:<port>/1/a/%2e%2e/b"` makes the mock log `b'/b\r\n'`, `/1/%2e%2e/` logs `b'\r\n'`, and with `--path-as-is` the first URL still logs `b'/a/../b\r\n'`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] `curl -sS "gopher://127.0.0.1:<port>/1/a/%2e%2e/b"` makes the mock log `b'/b\r\n'`, `/1/%2e%2e/` logs `b'\r\n'`, and with `--path-as-is` the first URL still logs `b'/a/../b\r\n'`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitTests/FitnessStd368Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: GopherSelector.RemoveDotSegments compared segments to literal "." and "..". Fix: %2e/%2E count as dots (ADR-1561). Tests: FitnessStd368Tests (7 removal cases, 1 path-as-is). Not verified: no live curl re-measure or Gophernicus run.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 33fa5877 70f5ec17 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Gopher removes %2e dot segments; FitnessStd368Tests green (ADR-1561)
