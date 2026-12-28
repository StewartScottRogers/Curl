---
id: BL-7542
title: Answer a proxy 407 that offers only the other of Basic and Digest
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.OtherScheme.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7542 — Answer a proxy 407 that offers only the other of Basic and Digest

## Goal

A forward proxy that changes its scheme between two 407 replies is answered as curl 8.24.0 answers it.

## Context

Left by BL-7518 (session lane 3, 2026-12-28, ADR-2024). A server's 401 to a Basic answer that offers only Digest, or the reverse, is now answered afresh under `--anyauth`, unless it offers Digest without `stale=true` while a nonce is held. The same rule for a proxy's 407 under `--proxy-anyauth` is not built, because Curl does not track the nonce a proxy gave. curl was not measured for the proxy yet: measure it first.

Also, on Windows: `--create-dirs --etag-save f/x/h -w ...` where `f` is a file ends with exit 23 in both programs, but curl 8.24.0 prints no `-w` text and Curl does.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
