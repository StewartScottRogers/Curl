---
id: BL-6847
title: Close GF-0148: A telnet transfer never calls the read callback of a CURLOPT_POST handle, so CURL_READFUNC_ABORT does not end it
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary, Curl.Engine.UnitTests, Curl.Original.Protocol.Telnet.UnitLibrary, Curl.Original.Protocol.Telnet.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6847 — Close GF-0148: A telnet transfer never calls the read callback of a CURLOPT_POST handle, so CURL_READFUNC_ABORT does not end it

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0148 (A telnet transfer never calls the read callback of a CURLOPT_POST handle, so CURL_READFUNC_ABORT does not end it), so a later gap analysis measures each of `behaviour:test1695` as `match`.

## Context

- Finding: GF-0148, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1695`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1695 (lib513 on a telnet:// URL: CURLOPT_POST with a read callback that returns CURL_READFUNC_ABORT): expected 'upstream test1695 passes', which is exit 42, actual 'curl did not finish within 20 seconds'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1695

Suggestion, copied from the finding:

Two changes are needed, both read from the code and not yet tried. First, in Curl.Engine.UnitLibrary, give a telnet:// transfer the handle's CURLOPT_READFUNCTION as its upload even without CURLOPT_UPLOAD, and add that stream to the reads FollowUnlessAbortedAsync watches. Today ReadCallbackPostBodyOf turns it into an HTTP form body the telnet handler does not read, and TransferContextFactory.UploadOf falls back to standard input. Second, in Curl.Original.Protocol.Telnet.UnitLibrary, TelnetUploadReader.TakeCompletedBuffer treats a failed read as the end of the upload and lets the session go on; a read the callback aborted must end the session, with '* operation aborted by callback' under -v and CURLE_ABORTED_BY_CALLBACK (42), as curl 8.24.0's lib/telnet.c does. A read that reaches its end must still leave the session receiving.

## Acceptance criteria

- [x] `behaviour:test1695`: Curl answers what curl 8.24.0 answers, `upstream test1695 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

No option changed, so --ai-help is unchanged. Engine: a telnet handle with a read callback uploads it without CURLOPT_UPLOAD (CallbackReadStream.AbortFailsTransfer makes its abort a RequestBodyReadFailedException, exit 42); Telnet: TelnetUploadReader.ReadFailure ends the session. test1695 added to the ratchet and passes. Engine's one failing quality member (ManagedMultiTransfer.QueuedMillisecondsLeft) is not from this task.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 27a24d49 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. test1695 passes; telnet read callback upload and abort
