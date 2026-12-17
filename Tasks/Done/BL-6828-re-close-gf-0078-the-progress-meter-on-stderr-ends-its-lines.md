---
id: BL-6828
title: Re-close GF-0078: The progress meter on stderr ends its lines differently from the reference curl (an extra restarted line for a second URL, a final line feed after -T .)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console, Curl.Console.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6828 — Re-close GF-0078: The progress meter on stderr ends its lines differently from the reference curl (an extra restarted line for a second URL, a final line feed after -T .)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0078 (The progress meter on stderr ends its lines differently from the reference curl (an extra restarted line for a second URL, a final line feed after -T .)), so a later gap analysis measures each of `behaviour:test675`, `behaviour:test1498` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0078 ([BL-2170, BL-6328]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0078, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test675`, `behaviour:test1498`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Both pass in process and differ only out of process (evidence 'was match; in-process and out-of-process differ', actual 'stderr differs'). test675 (two URLs with different user:password, reply '200 OK swsclose'): expected 'reference curl exits 0; stdout 136 bytes: HTTP/1.1 200 OK swsclose ...'; the reference stderr for the second transfer holds an extra zero meter line ended by CR LF before its '100 26 100 26' lines, Curl's has none. test1498 (http://%HOSTIP:%HTTPPORT/bzz/1498 -T .): expected 'reference curl exits 0; stdout 0 bytes'; the reference stderr ends after its last meter update with no line feed, Curl's ends with CR LF. Recorded under C:/curl-crosscheck/recorded/675 and /1498 (reference/stderr.txt against curl/stderr.txt). Reproduce: powershell -NoProfile -File Gap/Tools/Measure-ReferenceCrossCheck.ps1 -Measurement <run>/behaviour-unchecked.json -TestsData $env:LOCALAPPDATA/Curl/gap/upstream/8.22.0/tests/data -Candidate <run>/tree/Curl.Console/bin/Release/net10.0/curl.exe -OutFile $env:TEMP/behaviour.json, then compare each case's reference/stderr.txt with curl/stderr.txt.

Suggestion, copied from the finding:

In Curl.Console (ProgressMeterLines and the meter's line endings), match the reference curl: for test675, end the meter line and start a new one when the transfer restarts (the second URL's request on the first connection, which the server closed, retried on a new one); for test1498, leave the final line feed off when the '-T .' upload ends as the reference does. Measure both several times on the reference with Record-CurlExchange.ps1 first, to separate a fixed rule from timing.

## Acceptance criteria

- [x] `behaviour:test675`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 136 bytes: HTTP/1.1 200 OK swsclose\x0D\x0ADate: Thu, 09 Nov 2010 14:49:00 GMT\x0D\x0AContent-Type: text/html\x0D\x0AContent-Length: 26\x0D\x0A\x0D\x0Athe content would go here\x0A`, so the item measures `match`.
- [x] `behaviour:test1498`: Curl answers what curl 8.24.0 answers, `upstream test1498 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- test1498: a measurement artefact in this run. The run 2026-12-16_1923 already measured it `match` (behaviour.json); the gap was GF-0078's older entry, and BL-2170's fix (a `-T .` upload's meter ends with no newline) still holds. No change.
- test675: a real difference, found by measuring. Reference 8.24.0 (Git for Windows ucrt64, a Debug-enabled build, its warning goes on stdout/-V only) with `Record-CurlExchange.ps1 -Connections 2`, 45 ms apart: 5 of 6 meter runs have no restarted line (944 bytes); 1 (the cold first run) has it (1102) because the FIN lost the race and curl took `Connection died, retrying a fresh connect`. `-v`: 2 of 3 runs `Connection 0 seems to be dead, terminating` + `shutting down connection #0` with no `Reusing`. Curl produced the extra line 6 of 6, because its pool (ADR-0467 amendment, from 8.22.0) did not ask an idle connection used under a second ago. 8.24.0's `Curl_cpool_conn_seems_healthy` asks every idle connection. Fix in `PoolingConnector.IsFoundDead`: ask every idle connection, report `Connection N seems to be dead, terminating` (8.24.0's text, `, terminating` is new) and `shutting down connection #N`; `LivenessCheckIdleTime` removed. ADR-1650 (replaces ADR-0467's one-second rule). After the fix Curl's meter is 944 bytes, as the reference's usual answer; one in four runs drew an extra `0` line without a line feed, from the 1 second meter tick on a loaded host (runs took 2-5 s).
- Not an artefact, but out of `touches`: the fix is in `Curl.Networking.UnitLibrary` (`Transfer/Networking`), tested in `PoolingConnectorTests` and `HttpProtocolHandlerTests.ConnectionReuse`. The reference itself races, so a later measure of test675 can still differ run to run when the reference loses the race.
- Gates: Curl.Networking.UnitTests 5849 passed, Curl.Original.Protocol.Http.UnitTests 3218 passed, Curl.Conformance.UnitTests 4502 passed. Measure-CodeQuality (-Library Curl.Networking.UnitLibrary, measured from Curl.Networking.UnitTests only): 0 failing members among PoolingConnector's; the 7 failing are other files' members that other projects' tests cover (KerberosKdcProxyHttpsTransport ctor, DohDnsResolver, PooledConnection, QuicDialer, ConnectionCache, TcpConnector, TerminalPemPassPhrasePrompt). No option changed, so `--ai-help` is unchanged.
## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 5f9836be f244cc06 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. test675's idle-connection check now matches curl 8.24.0 (ADR-1650); test1498 already matched
