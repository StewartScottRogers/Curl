---
id: GF-0146
title: An SCP upload with --crlf is converted and sent instead of failing with exit 25
area: behaviour
platform: windows
key: behaviour:scp-upload-with-crlf-not-refused
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test694]
touches: [Curl.Original.Protocol.Ssh.UnitLibrary, Curl.Original.Protocol.Ssh.UnitTests, Curl.Ssh.UnitLibrary, Curl.Ssh.UnitTests]
task: BL-6845
tasks: [BL-6845]
---
# GF-0146 - An SCP upload with --crlf is converted and sent instead of failing with exit 25

## Summary

Curl differs from upstream curl in behaviour: An SCP upload with --crlf is converted and sent instead of failing with exit 25.

## Evidence

test694 (-T file --crlf scp://...): expected 'upstream test694 passes', actual '<verify><errorcode>: expected exit code 25, got 0'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 694

## Suggestion

In Curl.Original.Protocol.Ssh.UnitLibrary, make Scp/ScpFileUpload.UploadAsync refuse a non-empty upload when ConvertLineEndings is set: exit 25 with 'SCP cannot do CRLF conversions on upload', before any channel is opened and after the unknown-size check. Curl 8.24.0's lib/vssh/libssh2.c does this, and does the same for an ASCII transfer (data->state.prefer_ascii, -B), so refuse that too if the handler can see it. Add the failure beside SshTransferException.ScpUploadSizeUnknown in Curl.Ssh.UnitLibrary, and drop the CrlfUploadStream wrapping from the SCP path. An empty file still uploads, and SFTP keeps converting.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6845.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
