---
id: BL-7286
title: Send the file named by a < path line inside an --http-file multipart body
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitLibrary, Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7286 — Send the file named by a < path line inside an --http-file multipart body

## Goal

A `< ./file` line inside a multipart body of an `--http-file` request sends the file, or the run exits non-zero.

## Context

Left from fitness finding EXT-257 (review of 2026-12-23T0615) when BL-7211 re-checked it; BL-7060 fixed `<@ file`, `QUERY` and lower-case methods (ADR-1776). Measured 2026-12-23 with the Windows and Linux builds of `work/dark-factory`: a `POST` with `Content-Type: multipart/form-data; boundary=b` whose part is the line `< ./body.txt` sends the text `< ./body.txt`, exit 0. ADR-1073 reads `< path` only as the whole body.

## Acceptance criteria

- [x] The request above sends the file's bytes in the part, or exits non-zero and sends nothing.
- [x] An ADR, or an amendment to ADR-1776, states which `<` lines are read.
- [x] A focused platform-neutral unit test pins it.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Done in the `fix(http-file): BL-7286` commit, ADR-1883. Cause: only a whole-body `< path` was read. In a `multipart/*` body
each `<` and `<@` line now sends its file, bytes exact (surrogate escapes carry non-UTF-8 ones). Pinned by
`FitnessExt257MultipartTests` (the multipart cases failed before the fix). Not re-run against a server with the built curl.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 1557afe7 9bcad47e 2f33de60 aa16e487.
- 2026-12-24: Doing -> Done. CI run 51544547340 passed
