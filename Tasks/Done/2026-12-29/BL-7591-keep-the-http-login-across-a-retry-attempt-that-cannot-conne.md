---
id: BL-7591
title: Keep the HTTP login across a --retry attempt that cannot connect
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7591 — Keep the HTTP login across a --retry attempt that cannot connect

## Goal

A `--retry` attempt that never reaches HTTP leaves the kept authentication as curl 8.24.0 leaves it.

## Context

Found by the shift-end review (ADR-0710) of 3edc6eb562..d45e8b6375 on 2026-12-29 (types reviewer), by reading; not measured. `AuthenticationKeptAfter` (`ManagedEasyTransfer.Parsed.cs`, about line 173) rebuilds the kept state from any report, and `FailedConnectReport` (`HttpProtocolHandler.Connecting.cs`, about line 260) sets none of the login members, so a refused connect clears them. Trigger: `--anyauth -u u:p --retry 3 --retry-all-errors`; attempt 1 answers Digest and the connection dies, attempt 2 is refused at connect, attempt 3 starts without `Authorization`. The proxy's state has the same fault. See ADR-2024 (BL-7518).

## Acceptance criteria

- [x] curl 8.24.0 is measured in that sequence, for the server's and the proxy's login, and Curl sends the same requests and ends with the same exit code.
- [x] Unit tests pin it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 1, 2026-12-29. Curl differed; fixed. No ADR: Curl now does what curl does.

- Measured with curl 8.24.0 on Windows (official build) with the new `Record-CurlExchange.ps1 -RefuseAfterConnection`: a challenge, an answer that gets no reply, a refused connect, then a 200. `--anyauth` (Digest and Basic), `--digest`, `--proxy-anyauth` (Digest and Basic) and `--proxy-digest`. curl sends the login again with its first request after the refusal (`nc` counted on); Curl sent none. Both exit 0.
- Fix: the HTTP handler's failed-connect report repeats the authentication it started with and sets `TransferReport.FailedBeforeRequest`; the engine then also keeps the last 401's challenges. After the fix all six sequences send curl's requests.
- Also measured: the second answer refused (`-f`, ending 401 or 407), then the refusal. Curl now sends the login again, as curl does.
- One difference left, older than this task and the same with no refused connect: after a `--retry` of a transfer that ended with the server's 401, Curl answers the kept challenge with `nc=00000001` where curl sends `nc=00000002`. The proxy's count matches.
- Not measured on Linux: the change copies state and has no platform code.


## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: c8b4b391 5703cfaf c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52505548040 passed
