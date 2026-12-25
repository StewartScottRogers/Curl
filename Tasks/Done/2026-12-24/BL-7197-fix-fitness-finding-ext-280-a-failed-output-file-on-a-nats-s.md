---
id: BL-7197
title: Fix fitness finding EXT-280: A failed output file on a nats subscribe is reported as a network error
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsSession.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsProtocolHandler.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7197 — Fix fitness finding EXT-280: A failed output file on a nats subscribe is reported as a network error

## Goal

Finding EXT-280 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-280 [Low] (new): A failed output file on a nats subscribe is reported as a network error

- **Severity / confidence:** Low, Confirmed (2x).
- **Area / platforms:** nats, Linux.
- **Set-up:** any NATS server on P.
- **Repro:** `(sleep 1; curl -q -sS nats://127.0.0.1:P/ff -d a) & curl -q -sS -m 5 "nats://127.0.0.1:P/ff?count=1" -o /dev/full`
- **Expected:** exit 23, a write error. The same output with `?request` gives 23, `Failed writing body`.
- **Actual:** exit 56, `curl: (56) Recv failure: Connection was reset`. The connection was not reset, and a script that retries on 56 would retry a full disk.
- **Likely source:** `NatsSession.DeliverAsync` lets the output's `IOException` escape to the `catch (IOException)` in `NatsProtocolHandler.ExecuteAsync`.
- **Acceptance check:** the repro exits 23 with a write-error text.

## Acceptance criteria

- [x] EXT-280's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Already fixed, so no code changed here: commit `129c8f425f` (BL-7090) landed after the reviewed commit `23b14fca0e` and
made `NatsSession.WriteOutputAsync` end a failed write with exit 23.

Measured on 2026-12-24 with curl built from this branch, on Linux (.NET SDK container) against `nats:2-alpine`: the
repro ends with exit 23, `curl: (23) Failure writing output to destination, passed 1 returned 0`; the same subscribe to
stdout prints the message and exits 0. `NatsProtocolHandlerTests.ExecuteAsync_OutputFails_EndsWithWriteErrorAndSendsNothingMore`
already pins the subscribe and the `?request` form.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5d1f2b8b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. Already fixed by BL-7090, confirmed with the built curl; no code of its own. CI run 51564410909 passed on the branch that holds it.
