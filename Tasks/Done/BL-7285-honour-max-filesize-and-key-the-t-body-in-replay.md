---
id: BL-7285
title: Honour --max-filesize and key the -T body in --replay
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary, Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitTests, Documentation/Planning/Decisions, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Transfer]
requirement: none
created: 2026-12-23
completed: 2026-12-24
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

- [x] The first command exits 63 and writes no more than the limit.
- [x] The second exits non-zero, or ADR-1135 and the help of `--replay` state that `-T` content is not matched.
- [x] Focused platform-neutral unit tests pin both.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Done in the `fix(replay): BL-7285` commit, ADR-1882. Cause: `ExchangeKey` hashed only the `-d` body, and `ReplayAsync`
never read `MaxFileSize`. The key now holds the `-T` bytes (standard input is read into memory first, through the new
`WithUpload`), and a recorded body over the limit is exit 63 with no body written. Pinned by
`FitnessExt256LimitAndUploadTests` (3 of 6 cases failed before the fix). Not re-run by hand with the built curl.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 55f5710b ad923dc3 3e377f16 aa16e487.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
