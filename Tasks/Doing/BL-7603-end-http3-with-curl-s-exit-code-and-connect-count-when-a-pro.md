---
id: BL-7603
title: End --http3 with curl's exit code and connect count when a proxy breaks both tunnels
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7603 — End --http3 with curl's exit code and connect count when a proxy breaks both tunnels

## Goal

`--http3` through an HTTP proxy that breaks both the UDP and the TCP tunnel ends with the exit code and `%{num_connects}` that curl 8.24.0 gives.

## Context

Left over from BL-7598, whose Notes hold the measurements. With `--http3` (not `--http3-only`) both programs fail, but Curl reports the TCP attempt's exit code, 35, where curl often gives 56, 55 or 28, and counts 1 connect where curl counts 2.

## Acceptance criteria

- [ ] curl 8.24.0 is measured at least 20 times for each way the proxy breaks a tunnel, on Windows and Linux, and Notes say which answers are always the same and which depend on timing.
- [ ] Curl gives curl's exit code and `%{num_connects}` wherever curl always gives the same one.
- [ ] Unit tests pin them.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 36210775 6fa3df15 8970c151 c271975f efc6e1b7.
