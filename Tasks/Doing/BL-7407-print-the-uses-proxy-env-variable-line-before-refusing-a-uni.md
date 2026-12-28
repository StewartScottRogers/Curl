---
id: BL-7407
title: Print the Uses proxy env variable line before refusing a Unicode proxy name as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl, Transfer/Engine]
requirement: none
created: 2026-12-26
completed:
---
# BL-7407 — Print the Uses proxy env variable line before refusing a Unicode proxy name as curl does

## Goal

`-v` with a Unicode `http_proxy` and no UTF-8 locale writes the environment variable line before the refusal, as curl does.

## Context

Measured 2026-12-26 (BL-7387): curl 8.24.0 writes `* Uses proxy env variable http_proxy == 'http://bücher.example:18111'` and then `curl: (3) URL using bad/illegal format or missing URL`; Curl writes only the second line. Whether other proxy parse failures (exit 5 and 7) differ the same way was not measured.

## Acceptance criteria

- [ ] The command above writes both lines as curl 8.24.0 does, pinned by a unit test.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 4bf87281.
