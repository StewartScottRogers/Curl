---
id: BL-7285
title: Honour --max-filesize and key the -T body in --replay
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary, Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed:
---
# BL-7285 — Honour --max-filesize and key the -T body in --replay

## Goal

`--replay` refuses a body over `--max-filesize` with exit 63, and a `-T` upload of other content is not answered with the first recording.

## Context

The two "Also" points of fitness finding EXT-256 (review of 2026-12-23T0615), left when BL-7211 re-checked it; BL-7060 fixed the range cases. Measured 2026-12-23 with the Windows and Linux builds of `work/dark-factory`:

- `curl --record r URL -o x` of 16000 bytes, then `curl --replay r --max-filesize 10 URL -o y`: exit 0, 16000 bytes.
- `curl --record r -T u1 URL`, then `curl --replay r -T u2 URL` with other content: exit 0 and the answer recorded for `u1`.

ADR-1135 puts only the `-d` body in the exchange key and lists headers and `-F` bodies as left out; it says nothing about `-T`.

## Acceptance criteria

- [ ] The first command exits 63 and writes no more than the limit.
- [ ] The second exits non-zero, or ADR-1135 and the help of `--replay` state that `-T` content is not matched.
- [ ] Focused platform-neutral unit tests pin both.
- [ ] Changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 55f5710b ad923dc3 3e377f16 aa16e487.
