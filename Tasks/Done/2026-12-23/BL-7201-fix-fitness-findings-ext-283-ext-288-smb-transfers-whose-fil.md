---
id: BL-7201
title: Fix fitness findings EXT-283, EXT-288: smb transfers whose file shrinks: a download cut short with exit 0, an upload that never ends
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7201 — Fix fitness findings EXT-283, EXT-288: smb transfers whose file shrinks: a download cut short with exit 0, an upload that never ends

## Goal

Findings EXT-283, EXT-288 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-283 [Medium] (new): An smb download is cut short with exit 0 when the remote file shrinks during the transfer

- **Severity / confidence:** Medium (truncated file reported as success; happens with logs rotated by truncation). Confirmed, Windows twice and Linux once.
- **Area:** smb; smbs shares the code.
- **Set-up:** Samba with NT1 on P, share `share`, user `alice:alice`, 20,000,000-byte file `f`.
- **Repro:** run `curl -sS --limit-rate 4M -u alice:alice smb://127.0.0.1:P/share/f -o out`, and after 2 s run `truncate -s 3000000 f` on the server.
- **Expected:** a partial-file failure. The port knows the expected size from the open response, and its s3 handler gives exit 18 when a body ends early.
- **Actual:** exit 0 and no message. `out` was 9,043,968 bytes on Windows and 6,389,760 on Linux, not 20,000,000.
- **Likely source:** `SmbFileTransfer.ReadWindowAsync`: a short read ends the loop and returns `Success` without comparing `received` with `expected`.
- **Acceptance:** the repro exits 18. A file that does not change still exits 0.

### EXT-288 [Low] (new): An smb upload never ends when the local file shrinks during the transfer

- **Severity / confidence:** Low. Confirmed, Windows and Linux.
- **Set-up:** Samba with NT1 on P, 20,000,000-byte local file `f`.
- **Repro:** `curl --limit-rate 4M -T f -u alice:alice smb://127.0.0.1:P/share/f`; after 2 s, truncate `f` to 6,000,000 bytes.
- **Expected:** a prompt read or partial-file error.
- **Actual:** it hangs. Windows ended only at `-m 50` with exit 28; Linux was still running when killed after 20 s.
- **Likely source:** `SmbFileTransfer.WriteFileAsync` announces `dataLength` bytes when fewer were read, so the server waits for the rest.
- **Acceptance:** exits non-zero within 2 s of reaching the end of the file.

## Acceptance criteria

- [x] EXT-283's acceptance check holds on the platforms it names.
- [x] EXT-288's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Committed as 56d20b1f0d (ADR-1825). Cause: a short read ended a download as success without comparing with the opened size, and a write declared bytes a shrunk source no longer had. Smb tests: 263 passed, 10 skipped; the three tests of the new behaviour fail without the fix. Smb library inside the gates; format clean. Two existing "empty file" tests used an open response of 11 bytes and now give size 0. The two acceptance checks were not run against a Samba server: that needs a built curl binary, which lanes may not use until Stewart decides, so those criteria are unticked.

- 2026-12-23, lane 1: run against a real Samba 4.12.2 from the image `dperson/samba:latest` already on this computer (nothing installed): `docker run -p 127.0.0.1:14445:445 dperson/samba -u "alice;alice" -s "share;/share;yes;no;no;alice" -g "server min protocol = NT1" -g "ntlm auth = yes"`, container removed afterwards. Curl built from 77913cc981; Windows by `dotnet run --no-build`, Linux by the published `linux-x64` curl in a `dotnet/runtime:10.0` container sharing the server's network. EXT-283: `--limit-rate 4M` download of 20,000,000 bytes, `truncate -s 3000000` on the server after about 2 s: exit 18 on both (`transfer closed with N bytes remaining to read`); unchanged file exit 0, 20,000,000 bytes, on both. EXT-288: `--limit-rate 4M -T` of 20,000,000 bytes, local file truncated to 6,000,000 during the upload: exit 26 (`client read function EOF fail`) on both, at once (Windows 1.6 s after truncating with 2.2 MB sent; Linux the whole run took 2.9 s).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 74ef3889 121a7e1d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
