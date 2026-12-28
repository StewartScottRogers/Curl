---
id: BL-7480
title: Fix fitness findings EXT-312, EXT-324: extended schemes silently ignore -F, -I and -X, and -I takes a queue message
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitLibrary, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7480 — Fix fitness findings EXT-312, EXT-324: extended schemes silently ignore -F, -I and -X, and -I takes a queue message

## Goal

EXT-312, EXT-324 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-312 [Medium] (new): Extended schemes silently ignore -F, -I, -X and similar options; upload data is never sent, exit 0

- Confidence: Confirmed (coap, grpc, mcp, plugin, webtransport, socketio: Windows; plugin also Linux)
- Protocol/area: coap, grpc, mcp, webtransport, plugin (curl-proto-<scheme>), socketio
- Repro (server per scheme; all exit 0):
  1. `curl -F a=@up.txt coap://127.0.0.1:P/x` : the server receives a GET with no payload.
  2. `curl -F a=b webtransport://127.0.0.1:P/x` : the server receives an empty stream.
  3. `curl -F a=@up.txt mcp://127.0.0.1:P/mcp`, `-T up.txt`, `-X DELETE`, `-I`, `-b c=d` : all list the tools; no file, method or cookie is sent.
  4. `curl -F a=b --grpc-proto m.proto grpc://127.0.0.1:P/p.S/U` and `curl -I ...` : the RPC is executed with an empty message.
  5. `curl -F a=@f demo://h/p`, `curl -X DELETE demo://h/p`, `curl -I demo://h/p` with a curl-proto-demo helper on PATH : the helper is asked `get demo://h/p` and the body is printed.
  6. `curl -I coap://...` prints the whole body after the code line (GET); `curl -z '1 Jan 2040' coap://...` downloads anyway.
- Expected: the option is honoured or the transfer is refused with exit 4 before anything is sent, as s3, gs, az, oci do (ADR-1557: an option a scheme cannot honour is refused, never silently ignored) and as these same schemes do for -r and -C (ADR-1765).
- Actual: exit 0, empty stderr. A user who typed -F or -T believes the data was sent; -X DELETE and -I run a different operation.
- Likely location: CoapProtocolHandler, GrpcProtocolHandler, McpProtocolHandler, WebTransportProtocolHandler, HelperProtocolHandler.OptionRefusal, SocketIoProtocolHandler.
- Acceptance check: every repro exits 4 naming the option and the server receives nothing (or the data arrives).

### EXT-324 [Low] (new): -I / --head on an amqp, amqp1 or stomp receive removes the message from the queue and prints its body

- Confidence: Confirmed (RabbitMQ 4.4.0)
- Protocol/area: amqp, amqp1, stomp
- Repro: `curl -sS -d keepme "amqp://guest:guest@127.0.0.1:P/%2F/hd"; curl -sS -I "amqp://guest:guest@127.0.0.1:P/%2F/hd"`; the same with `amqp1://guest:guest@127.0.0.1:P/%2Fqueues%2Fhd` and `stomp://guest:guest@127.0.0.1:S/queue/hd` (-m 4).
- Expected: -I asks for no body and has no destructive effect, or is refused (as -r and -C are with exit 4).
- Actual: `keepme` is written, the message is acknowledged and the queue drops to 0 (amqp exit 0; stomp prints it, then waits until -m).
- Likely location: Amqp0ClientFlow, Amqp1ClientFlow, STOMP client flow (ITransferContext.NoBody ignored).
- Acceptance check: after the -I command the queue still holds the message and nothing of its body is printed.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-312's acceptance check holds on the platforms it names.
- [x] EXT-324's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Build, fast tests and the four quality gates proven by GitHub CI run 52231703421 (success).

- Fixed in one shared place: each extension handler declares the request options it understands (`IDeclaresRequestOptions`), and composition refuses any other with exit 4 before the handler runs (`UnderstoodRequestOptionRefusal`, ADR-2006, extending ADR-1557 and ADR-1765).
- Real runs on Windows against loopback listeners: every EXT-312 and EXT-324 repro (coap, webtransport, mcp, grpc, socketio, a curl-proto-demo helper, -I on amqp, amqp1, stomp) exits 4 naming the option; no connection, datagram or helper start. Platform-neutral code; not rerun on Linux.
- The focused tests are those of the shared fix, in Curl.Extension.Abstractions.UnitTests and Curl.Extension.Composition.UnitTests (the table fails when a new scheme declares nothing).
- Composition also wraps handlers in BL-7511's `StartLengthUploadProtocolHandler`; the refusal looks through it, and the `ExtendedProtocolHandlers.Create` test checks every scheme against the table, not the handler's own declaration. Repros rerun on the built tool after that rebase: same results.
- -I on a queue is refused: no queue client looks without taking.
- -A, -e and cookie files are unchanged (Curl.Api sets them for every URL; the storage schemes refuse them themselves). memcached keeps exit 2 for data given to get: its specification cases pin it.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 4c524e3a ffff300a 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52234280197 passed
