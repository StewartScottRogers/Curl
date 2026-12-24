---
id: BL-7256
title: Escape server text in the error messages of the extensions under Extended/Features
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/GrpcWeb, Extended/Features/Masque, Extended/Features/ObliviousHttp, Extended/Features/WebDavTools, Extended/Features/WebSocketExtendedConnect, Extended/Features/WebSocketRepl]
requirement: none
created: 2026-12-23
completed:
---
# BL-7256 — Escape server text in the error messages of the extensions under Extended/Features

## Goal

No error message of an extension under `Extended/Features` carries a byte below 0x20 that a server or proxy sent.

## Context

What BL-7228 did not cover. Read in the code on 2026-12-23, not measured: server text reaches an error message unescaped in `GrpcWebStatus` (`grpc-message`, percent-decoded, so `%1B` becomes ESC), `MasqueUpgrade.ParseStatus` (the proxy's status line), `HookRequest.ThrowIfNotAnswered` (Oblivious HTTP, the Content-Type), `WebDavMultistatusReader` (the status line), `WebDavSyncTransferHook` (hrefs), `Http2WebSocketClient` and `Http3ExtendedConnectClient` (`:status`), and possibly `WebSocketReplTransferHook` (the refused upgrade). Use `ServerTextEscaping.EscapeControlCharacters` (`Curl.Extension.Abstractions`). Look also for server text joined into messages without an interpolated string, in these and in the extensions under `Extended/Protocols`, which BL-7228 changed site by site.

## Acceptance criteria

- [ ] Each site named above either escapes the server's text or a test shows no control character can reach it.
- [ ] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a7f1a1ac 892cfaac c271975f efc6e1b7.
