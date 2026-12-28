---
id: BL-7495
title: Fix fitness findings STD-577, STD-646, STD-647: SSH known_hosts line ends, key file text and --hostpubmd5 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-0213-ssh-host-keys-are-checked-as-curl-s-libssh2-build-checks-them-and-a-refusal-is-exit-60.md, Documentation/Planning/Decisions/ADR-2016-known-hosts-line-ends-follow-the-platform-and-windows-keeps-comparing-hostpubmd5.md, Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpSession.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/SshProtocolHandlerTests.PlatformReference.cs, Wire/Ssh/Curl.Ssh.UnitLibrary/HostKeys/KnownHostsFile.cs, Wire/Ssh/Curl.Ssh.UnitLibrary/HostKeys/SshHostKeyChecker.cs, Wire/Ssh/Curl.Ssh.UnitTests/HostKeys/KnownHostsFileTests.ByteOrderMark.cs, Wire/Ssh/Curl.Ssh.UnitTests/HostKeys/KnownHostsFileTests.cs, Wire/Ssh/Curl.Ssh.UnitTests/HostKeys/KnownHostsFileTests.LineEnds.cs, Wire/Ssh/Curl.Ssh.UnitTests/HostKeys/KnownHostsFileTests.VerboseLines.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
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

- [x] STD-577's acceptance check holds on the platforms it names.
- [x] STD-646's acceptance check holds on the platforms it names.
- [x] STD-647's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in 8a7f322ca9, 749c0c0c2f, session lane 6, 2026-12-27; ADR-2016, which amends ADR-0213.
- STD-577: the CR of a CRLF line was dropped on every platform. It is now dropped on Windows only, where curl reads the file in text mode; elsewhere it stays part of the key, which then does not match (exit 60). Five forms of line end gave the same answer as curl 8.24.0 on Linux.
- STD-646: the first `-v` line was written before the default key was looked for. It now names the key found.
- STD-647: kept as it is and recorded in ADR-2016. The Schannel build of curl 8.24.0 (WinCNG, the reference of ADR-1641) compares `--hostpubmd5`: right value exit 0, wrong value exit 60. Only the official LibreSSL build answers `MD5 fingerprint not available`.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52241201508).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 76831ca4 9165f967 4a876d8a 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52245980753 passed
