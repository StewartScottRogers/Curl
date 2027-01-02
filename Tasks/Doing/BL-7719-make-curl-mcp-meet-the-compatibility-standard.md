---
id: BL-7719
title: Make curl-mcp meet the compatibility standard
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Mcp]
requirement: none
created: 2027-01-01
completed:
---
# BL-7719 — Make curl-mcp meet the compatibility standard

## Goal

The Curl MCP server answers a fault politely instead of disturbing its host, and each release records what it was tested on.

## Context

Standards/Compatibility.md in the ohreallymedia repository (commit 4c9629c), approved by Stewart on 2027-01-01: "approve the compatibility standard". Do not change the start scripts: holding back host updates is to be built once and shared.

## Acceptance criteria

- [ ] Every tool call has a time limit, and a garbled request, a hang and a crash in a tool leave the server answering or exiting cleanly, each covered by a test.
- [ ] Its README names the host releases it was tested on and how to turn it off and go back one release.

## Notes

- 2027-01-01 (broadcast from ohreallymedia): point 3 of its Standards/Compatibility.md now names the off switch: `%LOCALAPPDATA%\darkfactory\tools-off` (without LOCALAPPDATA, `~/.local/share/darkfactory/tools-off`). Every tool of ours reads it.

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: 677a8935 0bf7251f.
