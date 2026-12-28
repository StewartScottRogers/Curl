---
id: BL-7546
title: Write curl's -v lines for an sftp proxy connect that fails and for tftp's failures
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7546 — Write curl's -v lines for an sftp proxy connect that fails and for tftp's failures

## Goal

The `-v` lines and error texts below equal curl 8.24.0's.

## Context

Found by session lane 6 on 2026-12-28 while measuring BL-7528 and BL-7534 with curl 8.24.0. Nothing listens on port 1.

- Windows and Linux, `-v -m 5 -x http://127.0.0.1:1 sftp://127.0.0.1:1/`: curl writes `* closing connection #0` before its error line; Curl does not.
- Linux, `-x socks4://127.0.0.1:1 tftp://127.0.0.1:1/x`, and the same with `socks4a`, `socks5`, `socks5h` and `--preproxy`: curl says `Send failure: Destination address required`, Curl `Send failure: Socket is not connected` (exit 97 in both). On Windows both say the latter. Curl's text is `TftpProtocolHandler.SocksProxyFailureMessage`. The Linux reference was `curlimages/curl`, a musl build.
- Linux, `-v -m 1 tftp://127.0.0.1:1/x`: curl ends with `* closing connection #0`, Curl with `* shutting down connection #0`.
- Both, the same command: curl writes `set timeouts for state 0; Total 1000`, Curl the milliseconds left, such as `Total 869`.

Where the `sftp` line is lost was not looked into; `touches` names only the `tftp` side.

## Acceptance criteria

- [ ] Each case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 53d2beac 93ec4497 c271975f.
