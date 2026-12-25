---
id: BL-7256
title: Escape server text in the error messages of the extensions under Extended/Features
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/GrpcWeb, Extended/Features/Masque, Extended/Features/ObliviousHttp, Extended/Features/WebDavTools, Extended/Features/WebSocketExtendedConnect, Extended/Features/WebSocketRepl, Extended/Features/CompressionDictionary]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7256 — Escape server text in the error messages of the extensions under Extended/Features

## Goal

No error message of an extension under `Extended/Features` carries a byte below 0x20 that a server or proxy sent.

## Context

What BL-7228 did not cover. Read in the code on 2026-12-23, not measured: server text reaches an error message unescaped in `GrpcWebStatus` (`grpc-message`, percent-decoded, so `%1B` becomes ESC), `MasqueUpgrade.ParseStatus` (the proxy's status line), `HookRequest.ThrowIfNotAnswered` (Oblivious HTTP, the Content-Type), `WebDavMultistatusReader` (the status line), `WebDavSyncTransferHook` (hrefs), `Http2WebSocketClient` and `Http3ExtendedConnectClient` (`:status`), and possibly `WebSocketReplTransferHook` (the refused upgrade). Use `ServerTextEscaping.EscapeControlCharacters` (`Curl.Extension.Abstractions`). Look also for server text joined into messages without an interpolated string, in these and in the extensions under `Extended/Protocols`, which BL-7228 changed site by site.

## Acceptance criteria

- [x] Each site named above either escapes the server's text or a test shows no control character can reach it.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Lane 1, 2026-12-23: `Extended/Features/CompressionDictionary` added to `touches`, because the goal covers every
extension under `Extended/Features` and it puts the server's codings into its messages.

Lane 1, 2026-12-23: stopped before any code change, after a tool command was denied (a `cd` into a wildcard folder
followed by `sed` could not be checked against the `bin/` deny rule). Analysis, read in the code only:

- Needs `ServerTextEscaping.EscapeControlCharacters` at: `GrpcWebStatus` (the failed-call text, status and message);
  `GrpcWebTrailers` (the line with no colon); `MasqueUpgrade.ParseStatus`; `HookRequest.ThrowIfNotAnswered` (`type`);
  `WebDavMultistatusReader` (in `WebDavMultistatusResult.Refused` covers the status line, the root name's namespace and
  `XmlException` text); `WebDavSyncTransferHook` (both hrefs in the case collision, and `item.Href` in the GET failure:
  an absolute href's authority can hold control characters); `Http2WebSocketClient` and `Http3ExtendedConnectClient`
  (`:status`); `WebSocketReplTransferHook` (the refused upgrade quotes the server's status line).
- Also found, outside this task's `touches` but inside its goal: `CompressionDictionary` puts the server's
  `Content-Encoding` codings into its `InvalidDataException` messages (`CompressedResponseBody.DecodeOne`,
  `CompressionDictionaryTransferHook.DecodedBody`); escaping at the hook's one `catch` covers both.
- Not an error message, so to file as its own task: `--webdav-list` and `--webdav-sync` write the percent-decoded href
  into their output lines unescaped.
- Seen as already safe by reading: the other Masque, Oblivious HTTP and WebSocket frame messages (numbers or fixed
  text). Not exhaustively checked: the other extensions under `Extended/Features` and `Extended/Protocols`.

Lane 1, 2026-12-23: fixed in commit 45b375f5a5. Cause: each site put the server's text into its message as received.
All named sites, `GrpcWebTrailers` and `CompressionDictionary` now use `ServerTextEscaping.EscapeControlCharacters`
(no new ADR: the BL-7167/BL-7228 practice). The new tests failed before the fix. All seven changed libraries' tests,
`Curl.Conformance.Extended.UnitTests` and `Curl.Extension.Composition.UnitTests` pass, built with `-warnaserror`, and
`Measure-CodeQuality.ps1` shows no failing member in any of the seven. The solution-wide box is left for CI. The listing
lines of `--webdav-list` and `--webdav-sync` went to BL-7250. `dotnet format --verify-no-changes` reports import order in
two files this task did not change: `MasqueProxyRefusalExitCodeTests.cs` and `WebSocketReplExtension.cs`.
The extensions under `Extended/Protocols` and the other ones under `Extended/Features` were searched, not proved.
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a7f1a1ac 892cfaac c271975f efc6e1b7.
- 2026-12-23: Doing -> Backlog. Lane 1 stopped after a denied tool command, before any code change; analysis is in Notes.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a7f1a1ac 892cfaac c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
