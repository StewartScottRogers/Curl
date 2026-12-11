---
id: BL-6708
title: Fix fitness finding EXT-211: an xmpp message to a domain the server cannot reach exits 0; the server's bounce arrives after the port has closed
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Xmpp/Curl.Extended.Protocol.Xmpp.UnitLibrary/Client/XmppClientFlow.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6708 â€” Fix fitness finding EXT-211: an xmpp message to a domain the server cannot reach exits 0; the server's bounce arrives after the port has closed

## Goal

EXT-211 from the outside fitness review of 2026-12-10T2143 no longer reproduces: an xmpp message to a domain the server cannot reach exits 0; the server's bounce arrives after the port has closed. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs, Windows and Linux) · **Area:** `xmpp`, `xmpps`
- **Impact:** silent wrong operation (message lost, exit 0).
- **Setup:** `prosodyim/prosody:13.0` with `PROSODY_VIRTUAL_HOSTS=localhost`, `c2s_direct_tls_ports = { 5223 }` at the top of `prosody.cfg.lua`, a localhost certificate at `/etc/prosody/certs/localhost.{crt,key}`, 5222 published on `127.0.0.1:28222`, and `prosodyctl register alice localhost apw`.
- **Repro:** `curl -sS --cacert ca.pem -u alice:apw xmpp://localhost:28222/x@unreachable.invalid -d lost2 -w "[%{exitcode}]\n"`
- **Expected:** the port already fails a message the server refuses while the stream is open (`nosuch@localhost` → `curl: (8) XMPP stanza error: service-unavailable`; `a@b@c` → `jid-malformed`). For consistency, a message the server cannot route should also fail — wait a bounded time for a `<message type='error'>` before closing, or use an XEP-0184 receipt or an `<iq>` round trip — or the help should state that remote delivery is not confirmed.
- **Actual:** `[0]` after about 0.4 s. The Prosody log then shows `Sending error replies for 1 queued stanzas because of failed outgoing connection to unreachable.invalid` after the port disconnected.
- **Likely location:** `Extended/Protocols/Xmpp/Curl.Extended.Protocol.Xmpp.UnitLibrary/Client/XmppClientFlow.cs`, `RunAsync` (sends the message, then `StreamClose` and `DrainUntilClosedAsync` at once).
- **Acceptance check:** the repro exits non-zero naming `remote-server-not-found` (or `--extended-help` documents that remote delivery is not confirmed); `xmpp://localhost:28222/bob@localhost -d hi` still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

A message to another server's user now waits 3 s (TimeProvider) for a bounce before closing the stream; remote-server-not-found fails with exit 8 (ADR-1612). Local recipients and disco do not wait. Delivery is still unconfirmed on success. Xmpp UnitTests 99 pass, Conformance.Extended pass, library gates 100/100.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. Remote-bound xmpp messages wait 3 s for the bounce; ADR-1612.
