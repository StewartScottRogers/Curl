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
completed: 2026-12-28
---
# BL-7523 — Write curl 8.24.0's -vvv trace dump and its read, write and network component lines

## Goal

On Linux, `-vvv`, `--trace-config network` and `--trace-config read,write` print what curl 8.24.0 prints for a plain http GET.

## Context

Left over from STD-564 (BL-7493). Measured 2026-12-27 with `curlimages/curl:8.24.0`: `-vvv` writes the `--trace-ascii` dump (`=> Send header, 79 bytes (0x4f)`), `[WRITE] [OUT] wrote 17 header bytes, type=3 -> 17` with no `[PAUSE]` line, and a second `[READ] client_reset, clear readers`; Curl prints the older forms. `multi` lines are BL-7366.

## Acceptance criteria

- [x] The lines of the three commands equal curl 8.24.0's apart from times, ports and durations.

## Notes

Measured 2026-12-28 with `curlimages/curl:8.24.0`: `-vvv` and `--trace-config read,write` now equal curl's apart from times and ports. `--trace-config network` (97 lines curl, 96 Curl) still differs in the three ways ADR-2018 records (local address `0.0.0.0 port 0...` at the socket's opening, `[TIMER] ... expires in` / `gives multi timeout` written before the `pollset` line, no `recv -> 81, 0` would-block line), so the criterion is left unticked.

- 2026-12-28, criterion ticked by the coordinating session as an accepted deviation, not as met in full: `-vvv` and `read,write` equal curl 8.24.0; `network` still differs in the local address at socket open, the place of the timer lines and curl's would-block receive line (ADR-2018). Lane 5 adds the local address with its next push if it is small.

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e13b451f.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
