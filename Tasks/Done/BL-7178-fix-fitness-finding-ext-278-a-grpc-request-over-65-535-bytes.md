---
id: BL-7178
title: Fix fitness finding EXT-278: A gRPC request over 65,535 bytes hangs when the server sends response headers early
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7178 — Fix fitness finding EXT-278: A gRPC request over 65,535 bytes hangs when the server sends response headers early

## Goal

Finding EXT-278 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-278 [Medium] (new): A gRPC request over 65,535 bytes hangs when the server sends response headers early

- **Severity / confidence:** Medium, Confirmed. 2x on each platform, against a mock.
- **Area / platforms:** grpc. Windows and Linux.
- **Set-up:**
  - An HTTP/2 mock on P that sends its response HEADERS (`:status 200`, `application/grpc`) as soon as the request HEADERS arrive. It then reads DATA, returns WINDOW_UPDATE for the stream and connection, and replies after END_STREAM.
  - `m.proto` has `message M { string a = 1; }` and `service S { rpc U(M) returns (M); }` in package `p`.
  - `j200k.json` is `{"a":"<200,000 characters>"}`.
- **Repro:** `curl -q -sS -m 6 --grpc-proto m.proto -d @j200k.json grpc://127.0.0.1:P/p.S/U`
- **Expected:** the whole message is sent and the reply is written. HTTP/2 streams are bidirectional, so response headers do not end the request.
- **Actual:** the port sends exactly 65,535 bytes, stops, and waits. `curl: (28) Operation timed out ... with 0 bytes received`. Without `-m` nothing ends the wait.
- **Control:** the same message works when the mock sends its headers last. A 1 KB message works with early headers.
- **Likely source:** `GrpcHttp2Call.SendMessageAsync` returns on the first frame that arrives, which drops the unsent rest of the request.
- **Acceptance check:** the repro prints `"a": "ok"` and exits 0, and the mock counts the whole message.

## Acceptance criteria

- [x] EXT-278's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `GrpcHttp2Call` stopped sending the request at the first response frame. It now reads response frames while the rest of the request waits for window; only a status ends the sending. No ADR: it follows RFC 9113.
- Acceptance check run against a local h2 mock on Windows (`dotnet run`) and Linux (self-contained linux-x64 publish in WSL): `"a": "ok"`, exit 0, 200009 DATA bytes counted.
- Tests: `FitnessExt278Tests`; gRPC unit tests 262 passed; gates 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d24a845b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
