---
id: BL-7343
title: Keep compression dictionary headers off an http redirect hop
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/CompressionDictionary, Extended/Abstractions, Original/Protocols/Http, Protocols/Abstractions]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7343 — Keep compression dictionary headers off an http redirect hop

## Goal

An https transfer with `--compression-dictionary` that `-L` follows to an http URL sends no `Available-Dictionary`, `Dictionary-ID` or `dcb, dcz` to that hop.

## Context

ADR-1935 (BL-7339). The hook adds its headers to the whole transfer and curl's handler resends added headers on every redirect, so an https to http redirect carries them over http, which RFC 9842 section 8 forbids. Read from the code, not measured. The handler needs a way to mark headers as https only.

## Acceptance criteria

- [x] A unit test shows the hop to http carries no dictionary header and an https hop still does.

## Notes

- The fault does not happen, measured 2026-12-24 with the built Curl against a local http and https server (self-signed,
  `--cacert`), on Windows and on Linux (WSL, self-contained publish): a dictionary is stored from `/dict` over https,
  offered on the next https request and its `dcz` answer decoded; `-L` from https to http sends no `Available-Dictionary`
  or `dcb, dcz` to the http hop; https to https and http to https offer it on the https hop. `-L` runs the hook around
  each hop's handler and builds each hop from the command line's transfer, so nothing a hook added is carried over.
- No product code changed, so the new `CompressionDictionaryRedirectTests` pass without any fix: they were not seen to
  fail. The https to https test shows the same harness does offer the dictionary on a second hop.
- ADR-1935's "Not covered" section, which recorded the reading of the code as fact, is corrected. No new ADR.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 8ceec6da.
- 2026-12-24: Doing -> Done. CI run 51684663875 passed
