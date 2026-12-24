---
id: BL-7221
title: Count the connection to a silent proxy in num_connects for ftp and dict
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary/DictProtocolHandler.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7221 — Count the connection to a silent proxy in num_connects for ftp and dict

## Goal

%{num_connects} is 1 when -m ends an ftp or dict transfer that is still waiting for its proxy.

## Context

Found by BL-7055, which did the same for mqtt. Measured 2026-12-23 on Windows, curl 8.24.0, `-m 2 -w '%{num_connects}'`: `-x socks5h://<silent> ftp://h.invalid/t` 1 and `-x http://<silent> dict://h.invalid/d:x` 1; Curl 0 for both. http and https report 1 already. Other protocols were not measured.

## Acceptance criteria

- [x] Both measured cases report 1, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

- 2026-12-24 (session lane 2). Cause: `FtpProtocolHandler` and `DictProtocolHandler` let the cancellation from `-m` leave the proxy connect with no report, so `%{num_connects}` was 0. Fixed as BL-7055 did for MQTT (commit subject `fix(ftp): BL-7221 ...`; no ADR needed). After the last code change the built Curl and curl 8.24.0 (Windows) gave the same exit code, message and `-w` values through a silent proxy for socks5h, socks4a ftp; socks5h, http dict; http `-p` ftp; http ftps. Ftp.UnitTests 1524 passed, 9 skipped; Dict.UnitTests 163 passed, 4 skipped; Conformance.UnitTests 4713 passed, 1 skipped; both libraries 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 10f14a0d 9d90c317.
- 2026-12-24: Doing -> Done. CI run 51648415595 passed
