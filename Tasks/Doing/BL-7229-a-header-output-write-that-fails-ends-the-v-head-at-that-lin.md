---
id: BL-7229
title: A header output write that fails ends the -v head at that line and names the failure
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7229 — A header output write that fails ends the -v head at that line and names the failure

## Goal

When a header line cannot be written, `-v` shows the head up to that line, then curl's failure line, as curl 8.24.0 does.

## Context

Found while fixing BL-7153. Measured on Windows on 2026-12-23 with curl 8.24.0 and the built Curl, on `-v -L -O -J -C 2` against a `302` with `Location: /d/n.txt`, where writing the `Location` line fails with exit 23:

- curl 8.24.0: `< Location: /d/n.txt`, `* client returned ERROR on write of 20 bytes`, `* closing connection #0`.
- Curl: `< Location: /d/n.txt`, `< Content-Length: 0`, `< ` and then `* closing connection #0`, with no failure line.

Exit code and the `curl: (23)` line are the same. Read only, not measured: the handler writes the whole head to the header output at once, so every failing header write (`-D` to a full disk, a `Content-Disposition` name already taken) should show the same difference. Start in `HttpProtocolHandler.ResponseExchange.cs` and, for the wording, `Hosts/Curl/Curl.Console/OutputFileOpenFailureTransferEvents.cs`.

## Acceptance criteria

- [ ] The command above gives curl 8.24.0's `-v` lines, in its order.
- [ ] A focused unit test pins it; the `-D` and `Content-Disposition` cases are measured and pinned too.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 19151b27 35b9ce69 c271975f.
