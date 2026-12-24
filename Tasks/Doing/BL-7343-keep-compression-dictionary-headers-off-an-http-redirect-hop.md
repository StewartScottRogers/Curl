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
completed:
---
# BL-7343 — Keep compression dictionary headers off an http redirect hop

## Goal

An https transfer with `--compression-dictionary` that `-L` follows to an http URL sends no `Available-Dictionary`, `Dictionary-ID` or `dcb, dcz` to that hop.

## Context

ADR-1935 (BL-7339). The hook adds its headers to the whole transfer and curl's handler resends added headers on every redirect, so an https to http redirect carries them over http, which RFC 9842 section 8 forbids. Read from the code, not measured. The handler needs a way to mark headers as https only.

## Acceptance criteria

- [ ] A unit test shows the hop to http carries no dictionary header and an https hop still does.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 8ceec6da.
