---
id: BL-6748
title: File a Fix task for each curl 8.24.0 bug fix Curl lacks and no upstream case covers
priority: Normal
assignee: Claude
pipeline: direct
depends-on: [BL-6747]
touches: [Documentation/Planning/Curl-8.24.0-Fixes.md]
requirement: none
created: 2026-12-16
completed:
---
# BL-6748 — File a Fix task for each curl 8.24.0 bug fix Curl lacks and no upstream case covers


## Goal

Every curl 8.24.0 bug fix that changes what a user sees is in Curl already, or has a task.

## Context

ADR-1641 step 3. The gap office measures behaviour only through upstream's test cases, so a fix with no
case is invisible to it. `RELEASE-NOTES` in the 8.24.0 tarball lists about 450 fixes. Skip the ones
about curl's build, its own tests and documents, memory handling, and the TLS and SSH backends Curl
does not match. The rest are mostly under `tool*`, `cookie`, `hsts`, `http*`, `file`, `ftp`, `imap`,
`mqtt`, `pop3`, `smtp`, `tftp`, `urlapi`, `var`, `write-out` and `ws`.

For each one left, read the change between `curl-8_23_0` and `curl-8_24_0`, and check Curl's code or
run it. Examples with a visible result:

- `--rate` rejects trailing garbage
- fractional sizes such as `--max-filesize 1.3M` scale exactly
- an incomplete gzip, brotli or zstd stream is an error
- `-z` with a leading `-` accepts a `Last-Modified` equal to the given date
- `--etag-save` writes only after the transfer succeeds

Group fixes that share a library and a cause into one task, with narrow `touches` so lanes run them in
parallel. A fix an upstream case covers needs no task here if that case is in the vendored data
(BL-6747): the gap run files it.

## Acceptance criteria

- [ ] `Documentation/Planning/Curl-8.24.0-Fixes.md` lists each fix that was not skipped, with one of: already in Curl (file and line), covered by upstream case test<n>, or the BL-#### filed for it.
- [ ] The same document says which prefixes were skipped and why.
- [ ] Each filed task quotes the upstream fix and names the exit code or output bytes expected.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: f5a1f1d3 efdc170d 6fed0585.
