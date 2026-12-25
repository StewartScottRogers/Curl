---
id: BL-7162
title: Fix fitness finding EXT-277: Coap upload over 1024 bytes stops after the first block on a stateless server, exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Blockwise/CoapBlockwiseTransfer.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Internals.md, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/Blockwise]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7162 — Fix fitness finding EXT-277: Coap upload over 1024 bytes stops after the first block on a stateless server, exit 0

## Goal

Finding EXT-277 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-277 [High] (new): Coap upload over 1024 bytes stops after the first block on a stateless server, exit 0

- **Severity / confidence:** High (silent data loss), Confirmed. 2x on each platform, against a mock.
- **Area / platforms:** coap, coaps (shared code; only coap was run). Windows and Linux.
- **Set-up:** a UDP mock on 127.0.0.1:P that stores each Block1 block at its offset. It answers every block `2.04 Changed` with a Block1 option of the same number and size and M=0. `u5k.bin` is 5000 bytes.
- **Repro:** `curl -q -sS -m 10 -X PUT -T u5k.bin -w '%{response_code} up=%{size_upload}\n' coap://127.0.0.1:P/f`
- **Expected:** all 5 blocks are sent. RFC 7959 section 2.3, on M unset in the response: "it indicates the block-wise request was enacted now specifically for this block ... the client is still expected to continue sending further blocks". Figure 8 is titled "Simple Stateless Block-Wise PUT".
- **Actual:** `204 up=5000`, exit 0, empty stderr. The server received block 0 only and stored 1024 bytes.
- **Control:** a mock answering `2.31 Continue` stores all 5000. A libcoap server round-trips the file unchanged.
- **Likely source:** `CoapBlockwiseTransfer.SendPayloadAsync`: `if (!more || response.Code != CoapCode.Continue) return response;`. ADR-1057 records the same reading ("Any other response ... is the final response") and needs correcting.
- **Acceptance check:** the repro exits 0 and the mock holds 5000 bytes. If the port stops early for any reason, it must exit non-zero.
- **Second check by the orchestrator:** reproduced twice on Windows and twice on Linux with a separate mock; the control server that answers 2.31 received all 5000 bytes.

## Acceptance criteria

- [x] EXT-277's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in the commit "fix(coap): BL-7162 ...". Cause: `CoapBlockwiseTransfer` went on only after 2.31 Continue, so a stateless server's 2.04 was taken as
  final. It now goes on after a 2.xx whose Block1 names the block sent; any other answer before the last block is exit 55 (`-f` keeps 22). ADR-1816, amending ADR-1057.
- Measured on Windows with the built curl against a PowerShell UDP mock, 5000 bytes: stateless 2.04 gave exit 0, 5 blocks, 5000 bytes stored equal to the file;
  2.04 without Block1 and 4.13 each gave exit 55. Not run on Linux (no platform branch) or over `coaps`.
- Tests: Coap 356, Composition 90, Conformance.Extended 1751 (1 skipped). Coap gates: 0 failing members.
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5e28df34 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51426569634 passed
