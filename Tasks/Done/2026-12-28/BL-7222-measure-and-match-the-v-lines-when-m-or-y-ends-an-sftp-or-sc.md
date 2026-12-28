---
id: BL-7222
title: Measure and match the -v lines when -m or -Y ends an SFTP or SCP transfer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary]
requirement: none
created: 2026-12-23
completed: 2026-12-28
---
# BL-7222 — Measure and match the -v lines when -m or -Y ends an SFTP or SCP transfer

## Goal

An SFTP or SCP transfer that -m or -Y ends writes the same * lines as curl 8.24.0 under -v.

## Context

STD-578 names SFTP; BL-7055 did not re-measure it (no SSH server in its recorder). The engine writes curl's two closing lines when the handler puts `Curl.Engine.ClosingConnectionLine` on the cancellation; the Ssh handlers do not set it (read, not measured). TFTP was measured and matches.

## Acceptance criteria

- [x] Measured against curl 8.24.0 and any difference is pinned by a unit test and fixed.
- [x] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

Fixed in 59d386c9be: the SSH handler did not put its closing line on the cancellation. SFTP and SCP, download and upload, -m
and -Y, measured against curl 8.24.0 on Windows with an OpenSSH server in a local container, and downloads again with curl
8.24.0 on Linux: all write the timeout's text then "closing connection #0". CI run 52234041125 passed.

## Log

- 2026-12-23: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f6a99baa 9d90c317.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
