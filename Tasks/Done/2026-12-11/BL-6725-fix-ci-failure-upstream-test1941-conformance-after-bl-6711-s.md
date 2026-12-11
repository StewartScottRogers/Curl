---
id: BL-6725
title: Fix CI failure: upstream test1941 conformance after BL-6711 STD-456 folded CONNECT reply join
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorTests.ConnectReplyHead.cs]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6725 — Fix CI failure: upstream test1941 conformance after BL-6711 STD-456 folded CONNECT reply join

## Goal

Upstream test1941 passes again: a folded CONNECT reply header is stored with its line-ending blanks dropped, as curl does.

## Context

BL-6711 STD-456 added ConnectTunnelVerboseLines.UnfoldedHead, which kept the blanks ending a line before a fold ("from " + fold + " the\t" ...), so curl_easy_header returned "from  the\t connect" instead of "from the connect". Curl 8.23.0 trims them. Fix is in AppendContinuation.

## Acceptance criteria

- [x] test1941 passes in Curl.Conformance.UnitTests.
- [x] STD-456's folded-header test still passes.
- [x] A focused unit test in Curl.Networking.UnitTests pins the blank trimming (ADR-0482).

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 2cf899ae 8e28e1f8 06c67e85.
- 2026-12-11: Doing -> Done. Folded CONNECT reply lines drop the blanks ending the line before; test1941 passes.
