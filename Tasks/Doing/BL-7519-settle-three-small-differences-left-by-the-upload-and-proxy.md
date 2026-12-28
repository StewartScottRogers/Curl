---
id: BL-7519
title: Settle three small differences left by the upload and proxy work
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiateProxy.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7519 — Settle three small differences left by the upload and proxy work

## Goal

Three small differences from curl 8.24.0 are gone.

## Context

Found by session lane 3 on 2026-12-27; the `touches` are a guess, so narrow or widen them first.

- `-U u:p` with `--proxy-header "Proxy-Authorization:"`, which takes the header out, does not give curl's result. BL-7474 works on `--proxy-header` over an HTTP/2 proxy.
- `%{num_headers}` after an opened tunnel whose server then sends nothing (exit 52): the two programs differ, one gives 0 and the other counts the tunnel's 2 or 3 headers.
- `--libcurl <file>` without a URL: curl writes the file, Curl does not. BL-7503 works on the file's content.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
