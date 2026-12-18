---
id: BL-6845
title: Close GF-0146: An SCP upload with --crlf is converted and sent instead of failing with exit 25
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ssh.UnitLibrary, Curl.Original.Protocol.Ssh.UnitTests, Curl.Ssh.UnitLibrary, Curl.Ssh.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6845 — Close GF-0146: An SCP upload with --crlf is converted and sent instead of failing with exit 25

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0146 (An SCP upload with --crlf is converted and sent instead of failing with exit 25), so a later gap analysis measures each of `behaviour:test694` as `match`.

## Context

- Finding: GF-0146, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test694`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test694 (-T file --crlf scp://...): expected 'upstream test694 passes', actual '<verify><errorcode>: expected exit code 25, got 0'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 694

Suggestion, copied from the finding:

In Curl.Original.Protocol.Ssh.UnitLibrary, make Scp/ScpFileUpload.UploadAsync refuse a non-empty upload when ConvertLineEndings is set: exit 25 with 'SCP cannot do CRLF conversions on upload', before any channel is opened and after the unknown-size check. Curl 8.24.0's lib/vssh/libssh2.c does this, and does the same for an ASCII transfer (data->state.prefer_ascii, -B), so refuse that too if the handler can see it. Add the failure beside SshTransferException.ScpUploadSizeUnknown in Curl.Ssh.UnitLibrary, and drop the CrlfUploadStream wrapping from the SCP path. An empty file still uploads, and SFTP keeps converting.

## Acceptance criteria

- [x] `behaviour:test694`: Curl answers what curl 8.24.0 answers, `upstream test694 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

ScpFileUpload now refuses a non-empty upload with --crlf (exit 25, 'SCP cannot do CRLF conversions on upload') right after the unknown-size check, before any channel opens; an empty upload still uploads; SFTP keeps converting. Test 694 added to PassingUpstreamCases.txt. -B (prefer_ascii) is not visible to the handler (no ITransferContext member), so it is not refused.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: eaa78600 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. SCP --crlf non-empty upload refused with exit 25 as curl 8.24.0; test694 on the ratchet
