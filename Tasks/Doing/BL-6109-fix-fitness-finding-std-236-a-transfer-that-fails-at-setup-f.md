---
id: BL-6109
title: Fix fitness finding STD-236: a transfer that fails at setup (-F/-T missing file) rewrites the -c cookie jar and wipes the cookies already in it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6109 — Fix fitness finding STD-236: a transfer that fails at setup (-F/-T missing file) rewrites the -c cookie jar and wipes the cookies already in it

## Goal

STD-236 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: a transfer that fails at setup (-F/-T missing file) rewrites the -c cookie jar and wipes the cookies already in it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (data loss) · **Confidence:** Confirmed (Windows `-F`, `-T`, `-Z`; Linux `-F`) · **Area:** HTTP cookies / command line, both platforms.
- **Mock server:** any HTTP server, e.g. `127.0.0.1:24000` with `/hello`.
- **Repro** (in an empty directory):
  - `printf '# Netscape HTTP Cookie File\n\n127.0.0.1\tFALSE\t/\tFALSE\t0\tkeep\tme\n' > jar.txt`
  - `curl -sS -c jar.txt -F f=@nofile.txt http://127.0.0.1:24000/hello; cat jar.txt` (also with `-T nofile.txt`, and with `-Z`)
- **Expected (REF 8.22 and REF2 8.18):** `curl: (26) Failed to open/read local data from file/application`, exit 26; `jar.txt` is unchanged and still holds the `keep me` cookie. With no existing jar, no file is created.
- **Actual (.NET):** the same stderr and exit 26, but `jar.txt` is rewritten to only the three header lines — the `keep` cookie is gone. With no jar, a 135-byte `jar.txt` is created. The same cause makes `--hsts hs.txt` and `--alt-svc as.txt` appear (113 and 119 bytes) where curl creates neither.
- **Likely location:** `Curl.Console/CurlCommandRunner.cs`, `ReportAsync`, calls `transferPerformer.WriteCookieJarAltSvcAndHstsFilesAsync` (~line 2924) even when the transfer failed before its setup finished; curl never set `CURLOPT_COOKIEJAR`, HSTS or alt-svc in that case.
- **Acceptance check:** after the repro, `grep -c keep jar.txt` prints `1`; in an empty directory, `curl -sS -c j2.txt -F f=@nofile.txt http://127.0.0.1:24000/hello; ls j2.txt` reports "No such file".

## Acceptance criteria

- [ ] after the repro, `grep -c keep jar.txt` prints `1`; in an empty directory, `curl -sS -c j2.txt -F f=@nofile.txt http://127.0.0.1:24000/hello; ls j2.txt` reports "No such file".
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 7829749e 69116afe 3d836d5e.
