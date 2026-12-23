---
id: BL-7194
title: Fix fitness finding STD-616: Small command-line differences
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7194 — Fix fitness finding STD-616: Small command-line differences

## Goal

Finding STD-616 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-616 [Low] (new): Small command-line differences

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Low. **Confidence:** Confirmed. **Platforms:** both unless noted.

| Command | curl | port |
|---|---|---|
| `--ignore-content-length --max-filesize 6` on a 10-byte body | prints 6 bytes, `(63) Exceeded the maximum allowed file size (6) with 6 bytes` | prints nothing, `(63) Maximum file size exceeded` |
| `-iOJ` on a chunked reply with a trailer | trailer not in the file | `X-T: 1` added to the file (`-iO` is equal) |
| `--etag-compare e`, `e` holding only a newline | no `If-None-Match` | `If-None-Match: ""` |
| `--trace-config -ids --trace-ids -v` | ids shown, the last option wins | no ids |
| `-S -T f -T f U/a` | `Warning: Got more output options than URLs` | no warning |
| `--httpsig-keyid k` alone (Windows) | second line `curl: (2) Failed initialization` | line missing |
| `--socks5-gssapi-service ""` | exit 2, blank argument | accepted, exit 0 |
| `-T f http://` | exit 3 | exit 6, `Could not resolve host: f` |
| `--libcurl /dev/full` (Linux), or a locked file (Windows) | exit 0, silent | exit 2, raw .NET message |
| `-b`, `--hsts` or `--alt-svc` on a file another process has locked (Windows) | exit 26, `Failed to open/read local data from file/application` | exit 2, raw .NET message with the full path |
| `--etag-compare /proc/self/mem` (Linux) | sends the request, exit 0 | exit 2, `Input/output error` |
| `-C - -o x`, `x` unreadable or a directory (Linux) | `cannot open 'x'`, no request, exit 23 | sends the request, then exit 23 |
| `-T f -C 2 file:///.../f`, the same file | adds the rest once, exit 0 | adds to itself until `-m` (9 MB in 8 s) |

- **Likely source:** not located, except where the option names the area.
- **Acceptance:** each row matches the curl column.

## Acceptance criteria

- [ ] STD-616's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
