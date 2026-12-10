---
id: BL-6669
title: Fix fitness finding EXT-198: %{size_upload} after a refused publish depends on whether the body came from -d or -T
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsSession.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsProtocolHandler.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitTests/NatsRefusedPublishUploadSizeTests.cs, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client, Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitTests/Client/Amqp0RefusedPublishUploadSizeTests.cs, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client, Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitTests/Client/Amqp1RefusedPublishUploadSizeTests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6669 â€” Fix fitness finding EXT-198: %{size_upload} after a refused publish depends on whether the body came from -d or -T

## Goal

EXT-198 from the outside fitness review of 2026-12-10T1200 no longer reproduces: %{size_upload} after a refused publish depends on whether the body came from -d or -T. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-198`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** nats, amqp, amqp1 write-out on failure · **Platforms:** Windows, Linux
- **Setup:** `nats:2.15.3-alpine --user nu --pass npw` on `127.0.0.1:28422`; a 2 MiB file `2m.bin`.
- **Repro:** `curl -sS -u nu:npw nats://127.0.0.1:28422/foo -T 2m.bin -w "[%{exitcode} up=%{size_upload}]\n"`, then the same with `--data-binary @2m.bin`.
- **Expected:** `%{size_upload}` is the bytes actually sent, the same for either way of supplying the body.
- **Actual:** both end `curl: (63) NATS payload of 2097152 bytes is larger than the server's max_payload of 1048576` and send nothing; `-T` reports `up=2097152`, `--data-binary` `up=0`. On amqp and amqp1, where the body is sent and then refused (basic.nack, `amqp:resource-limit-exceeded`), `-T` reports `up=400000` and `-d` `up=0`.
- **Likely location:** the shared upload-progress reporting the extended protocols use for `-T` versus `-d` bodies (each handler's upload counter).
- **Acceptance check:** both NATS commands print `up=0`; a nacked amqp publish reports the same `up` for `-d @file` and `-T file`.

The review named no file that exists, so `touches` is empty; set it once the cause is found.

## Acceptance criteria

- [x] both NATS commands print `up=0`; a nacked amqp publish reports the same `up` for `-d @file` and `-T file`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the nats, amqp and amqp1 handlers returned failures with no upload size, so the engine substituted the upload stream position for -T (all of it read) and 0 for -d (post data counts on failure only for http/https). Fix (ADR-1607): on failure each handler reports the body bytes it actually sent, UploadSizeIsFinal (NatsSession.PayloadBytesSent, Amqp0/Amqp1ClientFlow.BodyBytesSent). NATS over max_payload reports 0 for both; a nacked or rejected amqp publish reports the body size for both. Tests: NatsRefusedPublishUploadSizeTests, Amqp0RefusedPublishUploadSizeTests, Amqp1RefusedPublishUploadSizeTests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: c54e873d 7a2e9792 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Refused nats/amqp/amqp1 publish reports bytes sent as size_upload for -d and -T (ADR-1607)
