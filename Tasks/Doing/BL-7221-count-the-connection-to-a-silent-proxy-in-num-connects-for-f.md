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
completed:
---
# BL-7221 — Count the connection to a silent proxy in num_connects for ftp and dict

## Goal

%{num_connects} is 1 when -m ends an ftp or dict transfer that is still waiting for its proxy.

## Context

Found by BL-7055, which did the same for mqtt. Measured 2026-12-23 on Windows, curl 8.24.0, `-m 2 -w '%{num_connects}'`: `-x socks5h://<silent> ftp://h.invalid/t` 1 and `-x http://<silent> dict://h.invalid/d:x` 1; Curl 0 for both. http and https report 1 already. Other protocols were not measured.

## Acceptance criteria

- [ ] Both measured cases report 1, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 10f14a0d 9d90c317.
