---
id: BL-7495
title: Fix fitness findings STD-577, STD-646, STD-647: SSH known_hosts line ends, key file text and --hostpubmd5 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Ssh/Curl.Ssh.UnitLibrary/HostKeys/KnownHostsFile.cs, Wire/Ssh/Curl.Ssh.UnitLibrary/HostKeys/SshHostKeyChecker.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary]
requirement: none
created: 2026-12-27
completed:
---
# BL-7495 — Fix fitness findings STD-577, STD-646, STD-647: SSH known_hosts line ends, key file text and --hostpubmd5 on Windows

## Goal

STD-577, STD-646, STD-647 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-577 [Low] (PARTLY FIXED): Linux: a CRLF `known_hosts` file is accepted where curl exits 60

- Confidence: Confirmed
- Protocol/area: sftp, scp on Linux
- Repro: write the server's `known_hosts` entries with CRLF line ends, then `curl -sS --knownhosts kh.crlf -u test:test sftp://127.0.0.1:P/config/f`
- Expected (curlimages/curl 8.24.0, libssh2 1.11.1): exit 60; the same file with LF ends exits 0.
- Actual: exit 0. The other four items of STD-577 (scp `-B` upload, `-B` sftp/file bytes, `%{size_request}`, `--pubkey` `-v` line) and the BOM case now match.
- Likely location: `KnownHostsFile` in `Curl.Original.Protocol.Ssh.UnitLibrary`.
- Acceptance check: exit 60 on Linux, or a recorded decision to stay lenient.

### STD-646 [Low] (new): SFTP/SCP `-v` says `private key file ''` when a default `./id_rsa` or `~/.ssh/id_rsa` is found

- Confidence: Confirmed
- Protocol/area: sftp, scp -v
- Repro: with `id_rsa` in the current directory or `$HOME/.ssh/`, `curl -v -k -u test: sftp://127.0.0.1:P/config/f`
- Expected: first line `* SSH: private key file 'id_rsa'` (or the full `.ssh/id_rsa` path).
- Actual: `* SSH: private key file ''`; the later `trying private key file` line names the file correctly.
- Likely location: SSH setup info lines.
- Acceptance check: the first line names the file.

### STD-647 [Low] (new): Windows: `--hostpubmd5` is accepted and compared where the official curl 8.24.0 build refuses it

- Confidence: Confirmed
- Protocol/area: sftp, scp host key pinning
- Repro: `curl -sS -u test:test --hostpubmd5 <correct md5 of the host key> sftp://127.0.0.1:P/config/f` against OpenSSH 10.3.
- Expected (official curl 8.24.0 Windows, libssh2 1.11.1): exit 60, `Denied establishing ssh session: MD5 fingerprint not available`, for any value.
- Actual: the right value downloads the file, exit 0; a wrong value gives `mismatch MD5 fingerprint...`. ADR-0213 records this behaviour from an 8.21.0 WinCNG build; the reference build has changed. The maintainer may choose to keep it and record it.
- Likely location: `SshHostKeyChecker.cs`.
- Acceptance check: same output as 8.24.0, or an ADR entry for 8.24.0.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-577's acceptance check holds on the platforms it names.
- [ ] STD-646's acceptance check holds on the platforms it names.
- [ ] STD-647's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 76831ca4 9165f967 4a876d8a 1f86c427 722cb6df c271975f 5b435bc9.
