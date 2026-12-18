---
id: BL-6859
title: Telnet -m: decide the Time-out text by a known upload size read to its end, not by a seekable stream (stdin from a regular file without -T, and the MemoryStream poll race)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetUploadReader.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitTests/TelnetProtocolHandlerMaxTimeUploadAbortTests.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6859 — Telnet -m: decide the Time-out text by a known upload size read to its end, not by a seekable stream (stdin from a regular file without -T, and the MemoryStream poll race)

## Goal

A telnet transfer ended by `-m` says `Timeout was reached` unless the upload has a known size (`-T file`) already read to its end, exactly as curl 8.24.0's tool read callback decides, whatever the stream's seekability.

## Context

Found by BL-6858 (CI fix after BL-6848). In curl 8.24.0 (`src/tool_cb_rea.c`), the tool's read callback returns 0 before checking `-m` only when `uploadfilesize` is known and fully read; otherwise it returns `CURL_READFUNC_ABORT` once `-m` passes, and `lib/telnet.c`'s `failf("Time-out")` is replaced by "Timeout was reached". Curl's `TelnetUploadReader.IsSizeKnownAndFullyRead` uses stream seekability instead, so:

- standard input redirected from a regular file with no `-T` (seekable, but curl's `uploadfilesize` is -1) wrongly keeps `Time-out`;
- `TelnetProtocolHandlerMaxTimeUploadAbortTests`' `MemoryStream` case depends on whether the empty read is polled before the fake clock moves, a race that made BL-6858's Console test differ between Windows and Linux.

Carry the upload's declared size (known only for `-T file`) to the telnet handler rather than inferring it from `CanSeek`.

## Acceptance criteria

- [x] The Time-out/Timeout-was-reached choice depends on a declared upload size read to its end, not on `Stream.CanSeek`.
- [x] A unit test pins standard input from a seekable stream with no declared size: exit 28, `Timeout was reached`.
- [x] The MemoryStream test no longer depends on poll order (deterministic on every platform).
- [x] Telnet and Console fast tests pass; Measure-CodeQuality shows 0 failing members for Telnet.

## Notes

The size is carried as a new `ITransferContext.UploadSizeIsDeclared` (a default interface member, false, so no wrapper context needed a change; `TransferContext` has the init property). `TransferContextFactory` sets it from the `-T` source it is given (`upload is { CanSeek: true }`: a `-T` file; `-T -` is the Console's never-seeking `StandardInputUploadStream`), never from the telnet standard-input fallback, so standard input redirected from a regular file has no declared size. The telnet reader's `IsSizeKnownAndFullyRead` is now `Finished && sizeIsDeclared`. Files outside `touches` changed: `TelnetProtocolHandler.cs` (the reader is nested there, not a file of its own), `ITransferContext.cs`, `TransferContext.cs`, `TransferContextFactory.cs`, and tests `TransferContextTests.cs`, `TransferContextFactoryTests.cs`, `TelnetProtocolHandlerMaxTimeTests.cs`. Known limit: wrapper contexts of extensions (hooked, retargeted) do not forward the flag, so a hooked telnet transfer of a `-T` file reads as undeclared. The sized-upload test is deterministic: the reply is handled and the empty upload polled before the connection's second read moves the fake clock.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: d1806f84 049ef439 072164d3 db8c3e31.
- 2026-12-17: Doing -> Done. telnet -m text decided by a declared upload size (-T file) read to its end, not by CanSeek
