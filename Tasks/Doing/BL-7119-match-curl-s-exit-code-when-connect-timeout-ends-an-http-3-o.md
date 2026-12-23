---
id: BL-7119
title: Match curl's exit code when --connect-timeout ends an HTTP/3-only dial to a closed port on Windows
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7119 — Match curl's exit code when --connect-timeout ends an HTTP/3-only dial to a closed port on Windows

## Goal

On Windows, `--http3-only --connect-timeout 1` to a closed UDP port ends as curl 8.24.0 ends it.

## Context

Seen while measuring BL-7107. On Windows, `--connect-timeout 1 --http3-only` to a closed UDP port on the loopback: curl 8.24.0 (curl.se build, ngtcp2 and LibreSSL) exits 28 after about 3 s; Curl exits 56 after about 0.4 s. The cause was not looked into, and neither the exact text nor other timeouts were compared.

## Acceptance criteria

- [ ] The exit code and stderr of both are measured with and without `--connect-timeout`, on Windows and Linux, and recorded in the notes.
- [ ] Curl gives curl 8.24.0's exit code and text for each, pinned by a unit test in `Curl.Networking.UnitTests`, or an ADR says why not.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 12362ca3 74ab4133 c271975f.
