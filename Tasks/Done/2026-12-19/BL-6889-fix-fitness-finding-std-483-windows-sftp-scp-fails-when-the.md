---
id: BL-6889
title: Fix fitness finding STD-483: Windows SFTP/SCP fails when the server's ECDSA key is the one in known_hosts or `--hostpubsha256`; official curl 8.24.0 for Windows succeeds
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Ssh/Curl.Ssh.UnitLibrary/Negotiation/SshAlgorithmPreferences.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6889 — Fix fitness finding STD-483: Windows SFTP/SCP fails when the server's ECDSA key is the one in known_hosts or `--hostpubsha256`; official curl 8.24.0 for Windows succeeds

## Goal

STD-483 from the outside fitness review of 2026-12-18T1524 no longer reproduces: Windows SFTP/SCP fails when the server's ECDSA key is the one in known_hosts or `--hostpubsha256`; official curl 8.24.0 for Windows succeeds. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** SFTP/SCP host key · **Platform:** Windows (Linux matches the reference)
- **Server:** `linuxserver/openssh-server:10.3_p1-r2-ls244` (`-p 127.0.0.1:P:2222`, `USER_NAME=test`, `USER_PASSWORD=test`, `PASSWORD_ACCESS=true`, with the review workspace's `docker/openssh-server/custom-cont-init.d`). It has RSA, ECDSA P-256 and Ed25519 host keys.
- **Repro:**
  1. Write `kh.txt` holding `[127.0.0.1]:P ecdsa-sha2-nistp256 <key>` (for example from `ssh-keyscan -p P -t ecdsa 127.0.0.1`).
  2. `curl -sS --knownhosts kh.txt -u test:test sftp://127.0.0.1:P/config/az.txt -w "[%{exitcode}]\n"`, and the same with `scp://`.
  3. `curl -sS --hostpubsha256 <base64 SHA-256 of the ECDSA host key> -u test:test sftp://127.0.0.1:P/config/az.txt -o NUL -w "[%{exitcode}]\n"`
- **Expected (official curl 8.24.0 win64, libssh2 1.11.1, `-v` says `libssh2 cryptography backend: openssl compatible`):** step 2 prints the file and `[0]`, also for the hashed form, the port-less form, a comma list, an uppercase name, and a file where the ECDSA line comes first. Step 3 prints `[0]`: the server's ECDSA key is agreed.
- **Actual:** step 2: `curl: (79) libssh2 method 'ecdsa-sha2-nistp256' failed: The requested method(s) are not currently supported`, `[79]`. Step 3: `curl: (60) Denied establishing ssh session: mismatch SHA256 fingerprint. Remote <RSA fingerprint>= is not equal to <ECDSA fingerprint>`: the port agrees the RSA key. On Linux all 23 known_hosts variants and the ECDSA pin match the reference.
- **Likely location:** `Wire/Ssh/Curl.Ssh.UnitLibrary/Negotiation/SshAlgorithmPreferences.cs`: `WindowsReference` copies the WinCNG libssh2 of Git for Windows curl (no ECDSA, RSA before Ed25519, ADR-1589), and `NarrowHostKeysTo` throws exit 79. The official 8.24.0 Windows build uses the OpenSSL-compatible libssh2 backend; the port's `-v` says `WinCNG`.
- **Acceptance check:** on Windows, steps 2 and 3 print the file (or nothing for `-o NUL`) and `[0]`, and `-v` names the same backend as official curl 8.24.0.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the console selected the WinCNG preset on Windows; official curl 8.24.0 win64 links libssh2 against OpenSSL. Fix (ADR-1663): `EngineComposition.SshAlgorithmPreferencesFor()` is the OpenSSL list on every platform, so Windows agrees ECDSA and `-v` names OpenSSL. Not re-measured against official 8.24.0 win64 (not installed here; the finding states its backend). `Gap/Tools/Measure-UpstreamCases.cs:170` still builds the RSA stand-in sshd on Windows (audit path, left to the `gap` branch; RSA still works with the new list). WindowsReference kept as the Git-for-Windows WinCNG preset (its tests unchanged). Tests: Engine 3585, Console 3807, Libcurl 1619, LibTest 1563, Ssh 1036, Conformance 4565 pass; Measure-CodeQuality (Engine, Ssh, Original.Protocol.Ssh): 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Windows offers the OpenSSL libssh2 list like every platform (ADR-1663); gates pass
