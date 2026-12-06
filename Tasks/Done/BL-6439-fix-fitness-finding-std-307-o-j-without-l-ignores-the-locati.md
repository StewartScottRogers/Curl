---
id: BL-6439
title: Fix fitness finding STD-307: `-O -J` without `-L` ignores the `Location` header when naming the file; curl 8.23.0 names the file after the Location
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/RemoteHeaderNameStream.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd307Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6439 — Fix fitness finding STD-307: `-O -J` without `-L` ignores the `Location` header when naming the file; curl 8.23.0 names the file after the Location

## Goal

STD-307 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `-O -J` without `-L` ignores the `Location` header when naming the file; curl 8.23.0 names the file after the Location. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-307`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 3 runs, Linux 2 runs, byo-curl 8.23.0) · **Area:** `-O -J` with a 3xx that is not followed, both builds · **Flag:** silent wrong operation (a different file is written, and where curl fails with exit 23 the port writes a file and exits 0)
- **Servers:** a mock that answers any request with the raw reply `HTTP/1.1 302 F\r\nLocation: /x/loc.txt\r\nContent-Length: 2\r\n\r\nhi`; and `mccutchen/go-httpbin:2.26.0` with `/redirect-to?url=…`.
- **Repro:**
  - `curl-port -s -O -J -w "%{filename_effective}\n" "http://127.0.0.1:P/raw/q.bin"` (mock)
  - `curl-port -s -O -J -w "%{filename_effective}\n" "http://127.0.0.1:P/redirect-to?url=/get/foo.txt"` (go-httpbin)
  - `curl-port -sS -O -J -w "%{filename_effective} %{exitcode}\n" "http://127.0.0.1:P/redirect-to?url=/"` (go-httpbin)
- **Expected (System32 curl 8.23.0, Git curl 8.22, byo-curl 8.23.0):** prints `loc.txt` and writes `hi` to `loc.txt`; prints `foo.txt`; for the bare `/`, prints an empty name and exits 23 with no file written. (WSL curl 8.18 still behaves like the port; this is newer curl behaviour.) A `Content-Disposition` name still wins over Location, and there the port already matches.
- **Actual (Windows and Linux):** writes `q.bin`; prints `redirect-to`; for the bare `/` prints `redirect-to 0`, writes the file and exits 0.
- **Likely location:** `Hosts/Curl/Curl.Console/RemoteHeaderNameStream.cs`, `RenamesAfterLocation`, which requires `followsRedirects` (`-L`); its comment cites curl 8.21.0 tests 1642 and 1643. curl 8.23.0 also renames from a 3xx Location without `-L`.
- **Acceptance check:** the mock repro prints `loc.txt` and creates `loc.txt` containing `hi`; the bare `/` repro exits 23 and writes no file.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the mock repro prints `loc.txt` and creates `loc.txt` containing `hi`; the bare `/` repro exits 23 and writes no file.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd307Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `RemoteHeaderNameStream.RenamesAfterLocation` required `-L` (curl 8.21.0 tests 1642/1643); curl 8.23.0 renames from a 3xx `Location` with or without `-L`. Measured 2026-12-05 with System32 curl 8.23.0 against a loopback mock (Record-CurlExchange.ps1): `Location: /x/loc.txt` gives `loc.txt` (exit 0); a `Location` ending in `/`, holding only a query, or empty gives an empty name, no file, exit 23 `client returned ERROR on write of 2 bytes` (also with `-L`); `http://h.example` gives `h.example`; a 200 with Location and a Content-Disposition name are unchanged. Name rule: text after the last `/` of the value minus query and fragment. Fix: dropped the `-L` requirement and the `followsRedirects` parameter, `RedirectLocationFileName.Find` returns empty for an empty segment and the authority for a pathless URL, and `DeferredOutputFileStream.RenameBeforeOpenToNothing` makes the first write fail. Not verified: a nameless Location with an empty body (no write), and Linux curl.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 5293924e 97689566 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. -O -J names the file after a 3xx Location without -L as curl 8.23.0 does; empty name exits 23
