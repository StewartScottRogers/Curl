---
id: BL-7229
title: A header output write that fails ends the -v head at that line and names the failure
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ExchangeSetup.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.HeaderWriting.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Hosts/Curl/Curl.Console/OutputFileOpenFailureTransferEvents.cs, Hosts/Curl/Curl.Console/DumpHeaderOutputStream.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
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

- [x] The command above gives curl 8.24.0's `-v` lines, in its order.
- [x] A focused unit test pins it; the `-D` and `Content-Disposition` cases are measured and pinned too.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Committed as `fix(http): BL-7229`. The handler wrote the whole head after the reader had reported it all. With a
  header output, the reader now holds the final head's headers and releases each just before writing it
  (`WriteHeadReportingEachHeaderFirstAsync`), so a failed write ends the `-v` head at that line.
- A header write failure is `client returned ERROR on write of N bytes` (`-v` and `curl: (23)`); an output that says
  how many bytes it took keeps libcurl's `Failure writing output to destination`. `-D` output rethrows a plain
  `IOException` so it takes the first wording.
- Checked 2026-12-23 with this build against curl 8.24.0 and a loopback server: the task's `-L -O -J -C 2` command
  gives curl's lines; `-J` with a taken `Content-Disposition` name gives them too, except curl wraps the warning line
  (filed separately); `-v -D -` to a closed pipe gives them. A `-D` file on a full disk was not measured on Windows.
- Not changed: a failure on an interim (1xx) head line still shows the lines reported while it was read.
- Curl.Console.UnitTests 3965 passed, Http 3437 passed, Curl.Conformance.UnitTests 4712 passed; gates 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 19151b27 35b9ce69 c271975f.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
