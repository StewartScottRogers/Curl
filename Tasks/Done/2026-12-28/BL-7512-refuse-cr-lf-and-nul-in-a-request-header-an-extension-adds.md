---
id: BL-7512
title: Refuse CR, LF and NUL in a request header an extension adds
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/TransferContextRequestHeaders.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7512 — Refuse CR, LF and NUL in a request header an extension adds

## Goal

No extension can put a second header line, or a second request, on the wire through `WithRequestHeaders`.

## Context

Found by session lane 4 while fixing BL-7462 (ADR-1996). `TransferContextRequestHeaders.WithRequestHeaders` adds each string as it is. The OAuth2 token is now checked where it is read; PrivacyPass and DPoP send base64url; HttpCache echoes a stored `ETag` and `Last-Modified` into conditional headers, where a bare CR from the server or an edited cache entry would pass.

## Acceptance criteria

- [x] A header holding CR, LF or NUL fails the transfer and nothing is sent, pinned by a unit test in `Curl.Extension.Abstractions.UnitTests`.
- [x] Changed libraries stay inside the four quality gates.

## Notes

- GitHub check 52221913645 passed (all jobs, gates included).
- One shared place: ExtensionHeaderRefusal, between the last hook and curl's handler and around request signers (exit 8, nothing sent). Touched TransferHookingProtocolHandler and TransferContextRequestSigning rather than TransferContextRequestHeaders. Amended ADR-1996.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e00df2da aa16e487.
- 2026-12-27: Doing -> Done. CI run 52225098129 passed
