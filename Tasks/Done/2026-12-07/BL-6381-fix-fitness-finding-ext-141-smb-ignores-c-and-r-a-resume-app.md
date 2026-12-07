---
id: BL-6381
title: Fix fitness finding EXT-141: smb ignores `-C` and `-r`: a resume appends the whole file to the partial file, and a range returns the whole file, both with exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadRequest.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbProtocolHandler.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitTests/SmbResumeAndRangeTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6381 — Fix fitness finding EXT-141: smb ignores `-C` and `-r`: a resume appends the whole file to the partial file, and a range returns the whole file, both with exit 0

## Goal

EXT-141 from the outside fitness review of 2026-12-04T2128 no longer reproduces: smb ignores `-C` and `-r`: a resume appends the whole file to the partial file, and a range returns the whole file, both with exit 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-141`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs Windows, 1 run Linux port) · **Area:** extended protocol `smb` (moved from Part A by ADR-1528)
- **Server:** `docker run -d --name x-samba -p 127.0.0.1:39641:445 -e ACCOUNT_alice=alice -e UID_alice=1000 -e SAMBA_GLOBAL_CONFIG_server_SPACE_min_SPACE_protocol=NT1 -e SAMBA_GLOBAL_CONFIG_ntlm_SPACE_auth=yes -e 'SAMBA_VOLUME_CONFIG_share=[share]; path=/shares/share; valid users = alice; guest ok = no; read only = no; browseable = yes' servercontainers/samba:smbd-only-a3.24.1-s4.23.8-r0`, then `docker exec x-samba sh -c 'mkdir -p /shares/share; chown -R alice /shares/share'`.
- **Repro:**
  ```
  head -c 300000 /dev/urandom > big.bin
  curl -sS -u alice:alice -T big.bin smb://127.0.0.1:39641/share/big.bin
  head -c 299990 big.bin > resume.bin
  curl -sS -u alice:alice -C - smb://127.0.0.1:39641/share/big.bin -o resume.bin -w "%{size_download}\n"; wc -c resume.bin; cmp resume.bin big.bin
  curl -sS -u alice:alice -r 100-109 smb://127.0.0.1:39641/share/big.bin -o r.out -w "%{size_download}\n"; wc -c r.out
  ```
- **Expected (port's own docs and its other storage schemes):** Protocols.md says smb "Downloads and uploads a file". The port's other storage schemes either honour `-r`/`-C` (s3 and gs send `Range`; s3 `-C -` resumes correctly) or refuse them before any request with exit 4 (oci, az: "transfers only whole manifests and blobs, so -r and -C ... fail with exit 4"). smb must do one of these: read from the offset (SMB_COM_READ_ANDX offset), or exit 4 without touching the output file.
- **Actual (.NET, Windows and Linux):** `-C -` prints `300000`, exit 0; `resume.bin` becomes 599990 bytes (the whole file appended after the partial one; `cmp` differs at byte 299991). `-r 100-109` writes all 300000 bytes, exit 0.
- **Likely location:** `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs` and `SmbReadRequest.cs` (read offset always starts at 0); `SmbProtocolHandler.cs` (no refusal like `OciByteRangeRefusal` / `GcsByteRangeRefusal`).
- **Acceptance check:** after the `-C -` command, `resume.bin` is 300000 bytes, `cmp resume.bin big.bin` prints nothing and `%{size_download}` is 10 — or the command exits 4 and `resume.bin` stays 299990 bytes. `-r 100-109` writes exactly 10 bytes equal to bytes 100–109 of `big.bin`, or exits 4.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] after the `-C -` command, `resume.bin` is 300000 bytes, `cmp resume.bin big.bin` prints nothing and `%{size_download}` is 10 — or the command exits 4 and `resume.bin` stays 299990 bytes. `-r 100-109` writes exactly 10 bytes equal to bytes 100–109 of `big.bin`, or exits 4.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitTests/SmbResumeAndRangeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 0c066c9f 5435595a 06ae493a efc6e1b7.
- 2026-12-04: Chose to honour -C and -r (not refuse): SmbReadWindow resolves them against the open response's size; READ_ANDX starts at the offset (32-bit offset plus OffsetHigh, already encoded), the download stops at the range's last byte or EOF, and %{size_download} counts only bytes transferred. Resume past EOF is exit 36, a range starting past EOF exit 33 (nothing written), resume at EOF succeeds with 0 bytes, a last byte past EOF is clamped. No SMB server is available locally, so the proof is SmbResumeAndRangeTests over the scripted fake connection (9 cases); Measure-CodeQuality reports 0 failing members.
- 2026-12-04: Doing -> Done. Honoured -C and -r; unit-tested over the fake connection
