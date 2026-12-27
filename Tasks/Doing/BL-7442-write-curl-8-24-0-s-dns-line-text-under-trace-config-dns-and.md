---
id: BL-7442
title: Write curl 8.24.0's [DNS] line text under --trace-config dns and all
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-27
completed:
---
# BL-7442 — Write curl 8.24.0's [DNS] line text under --trace-config dns and all

## Goal

Under `--trace-config dns` and `all`, Curl's `[DNS]` lines read as curl 8.24.0's do.

## Context

Seen in BL-7437 with curl 8.24.0 on Windows and Linux, `-v --doh-url` against a server on the same computer: curl writes
`[DNS] [A+AAAA] created DNS filter for H:P, transport=3` (no `queries=`, no `[DNS] added`), cache lookup,
`hostip_resolv started`, `resolve incomplete` and `still waiting` lines, and `get Nth result` lines. Curl writes the
8.21.0 wording (`DnsFilterTraceEvents.cs`). The lines that depend on curl's poll count cannot match one for one.

## Acceptance criteria

- [ ] Notes hold curl 8.24.0's lines, Curl's match them apart from times and poll repeats, and unit tests pin them, inside the quality gates.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d474ff45.
