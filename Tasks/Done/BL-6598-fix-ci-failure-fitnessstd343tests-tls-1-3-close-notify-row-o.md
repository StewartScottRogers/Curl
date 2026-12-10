---
id: BL-6598
title: Fix CI failure FitnessStd343Tests TLS 1.3 close_notify row on macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6598 — Fix CI failure FitnessStd343Tests TLS 1.3 close_notify row on macOS

## Goal

`FitnessStd343Tests.ReadAsync_HandBuiltTransportHoldsMoreAfterTheData_ReportsTheCloseNotifyWithTheDataRead` passes on Windows, Linux and macOS.

## Context

CI run 48335628367 (commit `3147075ed5`, job `Build and test (macos-latest)`, id 148424687875): the row `TLS 1.3, the close_notify follows the data` (added by BL-6556, commit 4e5d2b1fde) fails with exit SslConnectError, `schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION` - the test's in-process `SslStream` server cannot negotiate TLS 1.3 on macOS (.NET's Apple TLS backend), so the hand-built client gets no TLS 1.3 server. Windows and Linux pass. Move the TLS 1.3 row into its own test method excluded on macOS (`[OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]`), as other TLS 1.3 server tests in the repo do (check how they handle it first and follow that pattern).

## Acceptance criteria

- [x] The TLS 1.3 case no longer runs on macOS; the TLS 1.2 rows still run everywhere.
- [x] `dotnet build -warnaserror` is clean and the `FitnessStd343Tests` fast tests are green on Windows.

## Notes

Moved the TLS 1.3 row into its own test, excluded on macOS (same pattern as HandBuiltTlsConnectionClearTlsTests); shared body in a private helper. 13 FitnessStd343 tests green on Windows; macOS not verified locally.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 8cac4c72 842bdc56.
- 2026-12-09: Doing -> Done. TLS 1.3 close_notify row split out and excluded on macOS
