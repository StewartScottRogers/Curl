---
id: GF-0148
title: A telnet transfer never calls the read callback of a CURLOPT_POST handle, so CURL_READFUNC_ABORT does not end it
area: behaviour
platform: windows
key: behaviour:telnet-read-callback-abort-ignored
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test1695]
touches: [Curl.Engine.UnitLibrary, Curl.Engine.UnitTests, Curl.Original.Protocol.Telnet.UnitLibrary, Curl.Original.Protocol.Telnet.UnitTests]
task: BL-6847
tasks: [BL-6847]
---
# GF-0148 - A telnet transfer never calls the read callback of a CURLOPT_POST handle, so CURL_READFUNC_ABORT does not end it

## Summary

Curl differs from upstream curl in behaviour: A telnet transfer never calls the read callback of a CURLOPT_POST handle, so CURL_READFUNC_ABORT does not end it.

## Evidence

test1695 (lib513 on a telnet:// URL: CURLOPT_POST with a read callback that returns CURL_READFUNC_ABORT): expected 'upstream test1695 passes', which is exit 42, actual 'curl did not finish within 20 seconds'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1695

## Suggestion

Two changes are needed, both read from the code and not yet tried. First, in Curl.Engine.UnitLibrary, give a telnet:// transfer the handle's CURLOPT_READFUNCTION as its upload even without CURLOPT_UPLOAD, and add that stream to the reads FollowUnlessAbortedAsync watches. Today ReadCallbackPostBodyOf turns it into an HTTP form body the telnet handler does not read, and TransferContextFactory.UploadOf falls back to standard input. Second, in Curl.Original.Protocol.Telnet.UnitLibrary, TelnetUploadReader.TakeCompletedBuffer treats a failed read as the end of the upload and lets the session go on; a read the callback aborted must end the session, with '* operation aborted by callback' under -v and CURLE_ABORTED_BY_CALLBACK (42), as curl 8.24.0's lib/telnet.c does. A read that reaches its end must still leave the session receiving.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6847.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
