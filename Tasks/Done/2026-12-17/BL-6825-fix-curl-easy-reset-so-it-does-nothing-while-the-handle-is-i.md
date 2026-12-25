---
id: BL-6825
title: Fix curl_easy_reset so it does nothing while the handle is in a multi handle and forgets a learned RTSP Session ID, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Lifecycle.cs, Transfer/Engine/Curl.Engine.UnitLibrary/HandleRtspSession.cs, Hosts/Libcurl/Libcurl/Easy/CurlEasy.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedEasyTransferTests.ResetInMulti.cs, Hosts/Libcurl/Libcurl.UnitTests/Easy/CurlEasyResetInMultiTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6825 — Fix curl_easy_reset so it does nothing while the handle is in a multi handle and forgets a learned RTSP Session ID, as curl 8.24.0

## Goal

curl_easy_reset leaves a handle that is added to a multi handle untouched, and forgets an RTSP Session ID the server gave, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes). Two upstream changes, both read against `ManagedEasyTransfer.Reset` (`Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Lifecycle.cs`) and `CurlEasy.Reset` (`Hosts/Libcurl/Libcurl/Easy/CurlEasy.cs`):

- `curl_easy_reset: deny while added to multi [401]` (cc4fb3a18f): `curl_easy_reset` does nothing when `data->multi` is set. Curl's `Reset()` has no such check (it rebuilds `Options`, clears headers and `Info`), and `CurlEasy.Reset` also drops its bound MIME. `ManagedEasyTransfer` already knows its multi handle as `shared.MultiOwners.ContainsKey(this)` (used in `PerformAsync`).
- `rtsp: store received session Ids separately [283]` (de4f2f780a) adds `curlx_safefree(data->state.session_id)` to `curl_easy_reset`. Curl keeps the learned id in `HandleRtspSession.State` (an `RtspSessionState`), which `Reset` never touches, and `TakeChangedSessionId` returns early while the option and its set count are unchanged, so the id the server gave survives a reset: `CURLINFO_RTSP_SESSION_ID` is cleared (Info is rebuilt) but the next RTSP request still sends `Session:` with the old id. Not run: read from the code.

The CLI half of 283 was probed by BL-6788 (three RTSP URLs in one command send the same bytes in both builds), so only the library half is open.

## Acceptance criteria

- [x] A test in `Curl.Engine.UnitTests` (`ManagedEasyTransferTests.ResetInMulti.cs`) shows `Reset()` on a transfer added to a multi handle leaves its options as they were, and after `Remove` a `Reset()` restores the defaults.
- [x] A test in `Libcurl.UnitTests` (`CurlEasyResetInMultiTests.cs`) shows `CurlEasy.Reset()` while the handle is added to a `CurlMulti` keeps its bound MIME post.
- [x] A test in `Curl.Engine.UnitTests` shows that after a perform learned a Session ID from an RTSP reply, `Reset()` makes the next RTSP request send no `Session:` header.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

The `IEasyTransfer.Reset()` contract returns void; the task may change it to say whether the reset ran, in `Hosts/Api/Curl.Api.UnitLibrary`, and then lists that file in its touches.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 5cf53d8b 0c316d6a 4e67b912 b65a25f1.
- 2026-12-16: Implemented. IEasyTransfer gained a default IsAddedToMulti (touched Curl.Api.UnitLibrary, StoreBoundEasyTransfer and their test fakes); HandleRtspSession.ForgetSessionId clears the learned id. Quality measured from Libcurl.UnitTests, Curl.Api.UnitTests and Curl.Engine.UnitTests only: 0 failing members.
- 2026-12-16: Doing -> Done. curl_easy_reset does nothing while the handle is in a multi handle and forgets the RTSP Session ID, as curl 8.24.0
