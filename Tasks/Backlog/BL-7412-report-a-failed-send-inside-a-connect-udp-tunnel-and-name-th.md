---
id: BL-7412
title: Report a failed send inside a CONNECT-UDP tunnel and name the refused capsule type as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7412 — Report a failed send inside a CONNECT-UDP tunnel and name the refused capsule type as curl does

## Goal

A send that fails inside a CONNECT-UDP tunnel, and a capsule curl does not take, are reported as curl reports them.

## Context

Seen beside BL-7394 (ADR-1986). curl 8.24.0 on Windows, through a proxy that resets the tunnel right after its 101 reply, gave exit 55 `Send failure: Connection was aborted` on one run and exit 56 `Recv failure: Connection was aborted` on another. By reading, `CapsuleDatagramChannel.SendAsync` lets the `IOException` of a failed write through, which `QuicDialer` does not catch; not measured with the built Curl. For a capsule of type 33, curl's `-v` also writes `* Error! Invalid capsule type: 33`; Curl does not.

## Acceptance criteria

- [ ] A send that fails inside the tunnel gives a curl exit code and curl's line, pinned by a unit test.
- [ ] A capsule of another type writes curl's `-v` line naming the type, pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
