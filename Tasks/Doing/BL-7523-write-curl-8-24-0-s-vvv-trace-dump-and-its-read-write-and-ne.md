---
id: BL-7523
title: Write curl 8.24.0's -vvv trace dump and its read, write and network component lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console, CommandLine/Output/Curl.Output.UnitLibrary]
requirement: none
created: 2026-12-27
completed:
---
# BL-7523 — Write curl 8.24.0's -vvv trace dump and its read, write and network component lines

## Goal

On Linux, `-vvv`, `--trace-config network` and `--trace-config read,write` print what curl 8.24.0 prints for a plain http GET.

## Context

Left over from STD-564 (BL-7493). Measured 2026-12-27 with `curlimages/curl:8.24.0`: `-vvv` writes the `--trace-ascii` dump (`=> Send header, 79 bytes (0x4f)`), `[WRITE] [OUT] wrote 17 header bytes, type=3 -> 17` with no `[PAUSE]` line, and a second `[READ] client_reset, clear readers`; Curl prints the older forms. `multi` lines are BL-7366.

## Acceptance criteria

- [ ] The lines of the three commands equal curl 8.24.0's apart from times, ports and durations.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e13b451f.
