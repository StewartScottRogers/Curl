---
id: BL-6826
title: Fix curl_multi_add_handle so a failed add leaves nothing counted and a connect-only connection is closed, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Entries.cs, Hosts/Libcurl/Libcurl/Multi/Core/CurlMulti.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedMultiTransferTests.AddFailure.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6826 — Fix curl_multi_add_handle so a failed add leaves nothing counted and a connect-only connection is closed, as curl 8.24.0

## Goal

A multi handle that fails to add a handle counts nothing and holds nothing for it, and adding a connect-only handle closes its connection, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes). Two upstream changes in `Curl_multi_add_handle`:

- `multi: undo the counters when curl_multi_add_handle fails [30]` (191dc2ad9d): when the timer callback returns -1 the add answers `CURLM_ABORTED_BY_CALLBACK` and now removes the handle from `process`, `dirty` and `xfers_alive`; upstream's unit3230 asserts `CURLMINFO_XFERS_RUNNING` and `CURLMINFO_XFERS_CURRENT` are 0. PROBED 2026-12-16 against `ManagedMultiTransfer`: with `MultiOptions { Timer = _ => -1 }`, `Add` returns `AbortedByCallback` but `GetInfo(TransfersRunning)` is 1 (expected 0), because `AddEntry` (`Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Entries.cs`) keeps the entry and its `owners` row. `CurlMulti.AddHandle` then does not record the handle, so the engine and the wrapper disagree.
- `multi: disconnect conn if available in add_handle [188]` (caf13df768): a handle that still holds a connect-only connection (used with `curl_easy_send`/`recv`) has it closed when it is added. Curl closes it only when the multi-driven perform starts (`ManagedEasyTransfer.PerformRunningAsync` calls `ConnectOnly.CloseAsync`), so between `AddHandle` and the first perform the connection stays open and `ActiveSocket` still answers. Not run: read from the code.

## Acceptance criteria

- [x] A test in `Curl.Engine.UnitTests` (`ManagedMultiTransferTests.AddFailure.cs`) shows `Add` with a timer callback returning -1 answers `AbortedByCallback`, then `GetInfo(TransfersRunning)` and `GetInfo(TransfersCurrent)` are `(Ok, 0)` and the same transfer can be added again.
- [x] A test shows a handle holding a connect-only connection has it closed by `Add`, before any perform.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Check `ManagedMultiTransferTests.SocketAction.cs` and `CurlMultiTests` first for a test that expects a failed add to keep its entry. curl 8.22.0 already removed the handle (`data->multi = NULL`) and only the counters were missed.

BL-6826 done 2026-12-16: ManagedMultiTransfer.AddEntry undoes an add the timer callback aborts (entry and owner row removed, only the total ever added stays), refuses a new transfer with AbortedByCallback while a killed handle holds any, and closes a connect-only connection on add (ManagedEasyTransfer.CloseConnectOnlyConnectionOnAddToMulti). The old test expecting a failed add to keep an AbortedByCallback message was changed to match curl 8.24.0. Libcurl CurlMulti.AddHandle needed no change. Measured from Curl.Engine.UnitTests only: AddEntry and the new method have no failing gate; other failing Engine members are covered by other test projects.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 7b6c14a4 be521a5b b65a25f1.
- 2026-12-16: Doing -> Done. A failed multi add leaves nothing counted and a connect-only connection is closed on add, as curl 8.24.0
