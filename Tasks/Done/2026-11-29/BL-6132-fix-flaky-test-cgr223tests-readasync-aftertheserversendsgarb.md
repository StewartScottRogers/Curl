---
id: BL-6132
title: Fix flaky test Cgr223Tests ReadAsync_AfterTheServerSendsGarbageRecords_FailsWithTheAlertText under a loaded fast run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitTests/Cgr223Tests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6132 — Fix flaky test Cgr223Tests ReadAsync_AfterTheServerSendsGarbageRecords_FailsWithTheAlertText under a loaded fast run

## Goal

The test passes reliably in a loaded fast run.

## Context

Seen 2026-11-28 during BL-6116: `Curl.Networking.UnitTests` failed this one test (230 ms) in a full fast
run on a machine with other lanes building; it passed alone straight after. BL-4655 fixed an earlier flake
of the same test, so start with what that task changed.

## Acceptance criteria

- [x] The cause of the failure is named under Notes and removed from the test (or the code it exposes).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- 2026-11-28, lane 5. Cause: on Windows the client does not always negotiate TLS 1.3 with the test's
  default-protocol server. Under TLS 1.2 (AES-256-GCM) the test's 5-byte record is shorter than the
  8-byte nonce plus 16-byte tag, so Schannel answers `SEC_E_INCOMPLETE_MESSAGE` (0x80090318), which
  `TlsFailureMessages.AlertReadFailure` does not word as an alert, and the raw `IOException` escapes.
- Measured with a temporary parallel loop inside a full fast run of `Curl.Networking.UnitTests` (not
  committed). The unchanged test: alone, 6000 of 6000 passed; beside the other tests, 34796 of 40000
  failed with 0x80090318. By record, server pinned to TLS 1.2: type 0x63 or 0x17 with 5 bytes gave
  0x80090318; type 0x63 with 64 bytes gave `SEC_E_INVALID_TOKEN` (0x80090308); type 0x17 with 64
  bytes gave the expected alert text (6000 of 6000). Under TLS 1.3 every shape that handshook gave the
  expected text. A server pinned to TLS 1.3 alone often failed the handshake there with
  `SEC_E_ALGORITHM_MISMATCH`; the inference is that Schannel's process-wide session cache, filled by
  other tests' TLS 1.2 connections to `localhost`, makes the client offer TLS 1.2.
- Fix (test only): the server sends an application data record (0x17) of 64 junk bytes, and a second
  data row pins the server to TLS 1.2, so that path is exercised every run rather than only under load.
- No production code changed, so no quality run. A real server never sends a record that short as an
  alert, so no production change is wanted.
- CI on Linux and macOS: the change is platform-neutral (a complete record that fails to decrypt);
  the shift's CI watch covers it. `dotnet build` clean (0 warnings); fast tests: 115 assemblies passed.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 21fb5c2b 3d836d5e.
- 2026-11-28: Doing -> Done. Cgr223 garbage-record test sends a 64-byte application data record, which fails to decrypt under TLS 1.2 and 1.3
