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
completed: 2026-12-28
---
# BL-7542 — Answer a proxy 407 that offers only the other of Basic and Digest

## Goal

A forward proxy that changes its scheme between two 407 replies is answered as curl 8.24.0 answers it.

## Context

Left by BL-7518 (session lane 3, 2026-12-28, ADR-2024). A server's 401 to a Basic answer that offers only Digest, or the reverse, is now answered afresh under `--anyauth`, unless it offers Digest without `stale=true` while a nonce is held. The same rule for a proxy's 407 under `--proxy-anyauth` is not built, because Curl does not track the nonce a proxy gave. curl was not measured for the proxy yet: measure it first.

Also, on Windows: `--create-dirs --etag-save f/x/h -w ...` where `f` is a file ends with exit 23 in both programs, but curl 8.24.0 prints no `-w` text and Curl does.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by session lane 3 on 2026-12-28 in b1fb325ef7 (proxy) and c9a93f419d (`--etag-save`); ADR-2024 is amended. Measured with curl 8.24.0 on Windows and Linux.

Forward proxy, `--proxy-anyauth`:

- A 407 to a Basic answer that offers only Digest, or the reverse, is answered with the other scheme. While a nonce is held, Digest without `stale=true` ends the transfer with the 407; with it, it is answered.
- The picked scheme goes to the proxy with the first request of the next redirect hop or `--retry` attempt, and the proxy's nonce stays held there. Both hold for any host. The server's nonce stays held for the same scheme, host and port only.
- Proxy credentials go only into `Proxy-Authorization`.
- The requests the proxy received and the `-v` lines are equal in every forward proxy case.

Different and left, filed as a follow-up task: a `-p` tunnel whose proxy asks for Digest, then Basic, then Digest again. A forward proxy hop followed by an `https` tunnel hop was not measured.

`--create-dirs --etag-save` whose directory cannot be made: only `curl: Error creating directory f/x`, no `(23)` line and no `-w` text, exit 23, and the run ends. Under `-Z` a first batch is abandoned: the transfers before it are reported with exit 23. Past the first batch curl writes the directory line twice; that is now in `Known-Upstream-Curl-Defects.md`.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52337934725 passed
