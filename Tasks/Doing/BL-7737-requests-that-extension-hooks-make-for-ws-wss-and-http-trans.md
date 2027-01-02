---
id: BL-7737
title: Requests that extension hooks make for ws, wss and http transfers go over --npipe and --vm-socket, not beside them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary, Extended/Features/WebSocketExtendedConnect]
requirement: none
created: 2027-01-01
completed:
---
# BL-7737 — Requests that extension hooks make for ws, wss and http transfers go over --npipe and --vm-socket, not beside them

## Goal

`--ws-extended-connect h2` with `--npipe` or `--vm-socket` opens the pipe or socket, or is refused with nothing sent over IP.

## Context

Found while fixing BL-7731. Measured with the built curl: `--npipe \\.\pipe\nosuch --ws-extended-connect h2 ws://127.0.0.1:P/a` connects to port P over TCP. Read from the code: transfer hooks get curl's own connector when the connection hook reaches one endpoint only (`ConnectionHooks.ExtensionRequestConnectorOver`, ADR-1815), which suits requests to another host but not a hook that carries the transfer itself. Other transfer hooks that open the transfer's own connection may do the same (not checked).

## Acceptance criteria

- [ ] The measured command sends nothing to port P.
- [ ] Requests to another host (token endpoint, collector) still keep curl's connector.
- [ ] Focused unit tests pin both.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: 0740d9dd 77059865 4dcb4cdd.
