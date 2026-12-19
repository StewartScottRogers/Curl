---
id: BL-6904
title: Fix fitness findings: exit codes and refusal text of plugin, coap, dns and mcp (EXT-222, 223, 228)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Client/DnsQueryProtocolHandler.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpProtocolHandler.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6904 — Fix fitness findings: exit codes and refusal text of plugin, coap, dns and mcp (EXT-222, 223, 228)

## Goal

Findings EXT-222, EXT-223 and EXT-228 no longer reproduce. They are grouped into one task because each is a small Low difference in exit code or message text of an extended protocol.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

All three are Low (Stewart, 2026-12-10: merge the Low findings into clusters). For EXT-223 the dns handler file is DnsQueryProtocolHandler.cs; the IOException comes from Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs (OpenAndWriteAsync): map it to CurlExitCode.WriteError as RedisClientFlow does.

The finding(s), verbatim:

### EXT-222: plugin protocol refusals name options the user did not give (`--netrc-file` shown as `-u`, `--dpop` shown as `-H "DPoP: ..."`)

- **Severity:** Low · **Confidence:** Confirmed · **Area:** plugin protocol `curl-proto-*` · **Platform:** Windows, Linux (shared code)
- **Setup:** a helper `curl-proto-r6ok` on `PATH` that answers `get` and `put`; `dpop.pem` any EC P-256 private key.
- **Repro:**
  1. `printf 'machine host login nu password NETRCSECRET\n' > nrc; curl --netrc-file nrc r6ok://host/p`
  2. `curl --dpop dpop.pem r6ok://host/p`
- **Expected:** ADR-1552 and the EXT-208 fix name the option the user gave (as EXT-208 now does for `--oauth2-client-credentials`): exit 4, naming `--netrc-file` (or `.netrc`), and naming `--dpop`.
- **Actual:** 1: `curl: (4) r6ok:// cannot take -u credentials: the curl-proto helper protocol has no channel for them`. 2: `curl: (4) r6ok:// cannot take -H "DPoP: ...": a curl-proto helper cannot be handed an authorization`. The exit code (4) is right in both, and nothing reaches the helper.
- **Likely location:** `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs`, `OptionRefusal` and `UncarriableOption`.
- **Acceptance check:** the two messages name `--netrc-file` and `--dpop`.

### EXT-223: coap and dns exit 2 "Could not create the output file" for an `-o` that cannot be written; HTTP and the other extended protocols exit 23

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `coap`/`coaps`, `dns` output · **Platform:** Windows, Linux
- **Server:** `curlreview/coap:1` (UDP 5683 on `127.0.0.1:PC`); `coredns/coredns:1.15.0` (53/udp+tcp on `127.0.0.1:PD`, zone `test.local`).
- **Repro:** `curl -sS coap://127.0.0.1:PC/ -o nodir/x -w "[%{exitcode}]\n"`; `curl -sS dns://127.0.0.1:PD/www.test.local -o nodir/x -w "[%{exitcode}]\n"` (Linux: `-o /nonexistent/x`).
- **Expected:** `curl: (23) client returned ERROR on write of N bytes` and `[23]`, as the port's own `http://`, redis, grpc, kafka, nats, stomp, signalr, smb, mqtt5 and amqp give for the same `-o`. Exit 2 means a failed initialisation, which a script would read wrongly.
- **Actual:** `curl: (2) Could not create the output file nodir/x.`, exit 2, and the `-w` output is not written. Writing to `/dev/full` instead exits 23, so the two failure paths disagree.
- **Likely location:** the coap and DnsQuery handlers (`Extended/Protocols/Coap/…/Client/CoapProtocolHandler.cs`, `Extended/Protocols/DnsQuery/…`): the `IOException` from `Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs` `OpenAndWriteAsync` (line 334) is not mapped to `CurlExitCode.WriteError`, as `RedisClientFlow` does at line 165.
- **Acceptance check:** both repros print `curl: (23) client returned ERROR on write of …` and `[23]`, on Windows and Linux.

### EXT-228: mcp exits 43 for malformed `-d`; grpc, signalr and socketio exit 2 for the same mistake

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `mcp`/`mcps`/`mcp+stdio` · **Platform:** Windows (shared code)
- **Server:** `curlreview/mcp:1` on `127.0.0.1:PM`.
- **Repro:** `curl -sS mcp://127.0.0.1:PM/mcp -d '{"name":' -w "[%{exitcode}]\n"`
- **Expected:** exit 2, as the port gives for malformed `-d` in its other extended protocols: grpc `(2) -d: the data is not a … message as JSON`, signalr `(2) SignalR: -d must be a JSON object …`, socketio `(2) Socket.IO: the data to emit must be a JSON array …`.
- **Actual:** `curl: (43) MCP: the data must be a JSON object with a string "name" and an optional object "arguments"`, `[43]`. Exit 43 is CURLE_BAD_FUNCTION_ARGUMENT, an internal libcurl error.
- **Likely location:** `Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpProtocolHandler.cs`, line 39 (`CurlExitCode.BadFunctionArgument`).
- **Acceptance check:** the repro prints `[2]`.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-222, EXT-223, EXT-228 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Evidence: plugin refusals now name `--netrc-file` (credentials message lists -u, --netrc, --netrc-file) and `--dpop` (DPoP header); coap and dns map a write IOException to exit 23; mcp malformed -d exits 2. New tests: FitnessExt222Tests, CoapUnwritableOutputTests, a dns test; mcp test updated. Fast tests: Plugin 97, Coap 342, DnsQuery 300, McpClient 251 all pass; Measure-CodeQuality 0 failing members for each of the four libraries.

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 019d7624 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. EXT-222, EXT-223, EXT-228 fixed; unit tests and quality gates green for plugin, coap, dns, mcp
