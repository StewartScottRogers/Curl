---
id: BL-6920
title: Close GF-0159: The progress meter's once-a-second tick can write a status line before the meter's header lines
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TransferProgressRecorder.cs, Transfer/Engine/Curl.Engine.UnitTests/TransferProgressRecorderTests.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.ProgressMeter.cs]
requirement: none
created: 2026-12-18
completed:
---
# BL-6920 — Close GF-0159: The progress meter's once-a-second tick can write a status line before the meter's header lines

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0159 (The progress meter's once-a-second tick can write a status line before the meter's header lines), so a later gap analysis measures each of `behaviour:test344` as `match`.

## Context

- Finding: GF-0159, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test344`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test344 (GET with --etag-compare and --etag-save naming a file that does not exist) passed in-process, but the reference cross-check found a difference. Expected 'reference curl exits 0; stdout 0 bytes: ', actual 'stderr differs'. Both binaries exit 0 and send the same request bytes (User-Agent: curl/8.24.0, If-None-Match: ""). Only stderr differs. After the two 'Warning: Failed to open ...etag344' lines, the reference writes '  % Total    % Received ...' then '  Dload  Upload ...' then the status lines. Curl first writes '\r  0      0   0      0   0      0      0      0           00:01              0' with no header in front of it, then the two header lines, then the zero status line. The recordings are in C:\curl-crosscheck\recorded\344\{reference,curl}\stderr.txt. Curl took 3624 ms and the reference 379 ms (timing.json), so Curl's one-second tick fired around the moment the transfer started. Reproduce from the repository root (the difference is timing-dependent and may need several runs): powershell -NoProfile -File Record-CurlExchange.ps1 -Port 18990 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\nContent-Type: text/html\r\n\r\n' -CurlArgs 'http://127.0.0.1:18990/344','--etag-compare','etag344','--etag-save','etag344' -OutDirectory $env:TEMP\t344 -Curl <tree>\Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe, then look at $env:TEMP\t344\stderr.txt. The cross-check itself: Gap\Tools\Measure-ReferenceCrossCheck.ps1 run on the run's work-windows\behaviour-unchecked.json.

Suggestion, copied from the finding:

In Curl.Engine.UnitLibrary, TransferProgressRecorder.StartRequest (reached from ReportTransferStarted, ReportRequestRetried and ReportRequestResentOnFreshConnection) and ReportTransferDone do not take the gate lock. ReportTimePassed, ReportDownloaded, ReportUploaded, ReportProxyConnectSent and Finish all do. The ticker that the constructor starts can therefore run ReportTimePassed on another thread while StartRequest is setting HasTransferStarted and calling WriteLive. The runner's live writer, CurlCommandRunner.WriteProgressMeterLive in Hosts/Curl/Curl.Console/CurlCommandRunner.ProgressMeter.cs, claims the header lines (TakeProgressMeterHeaderLines sets ProgressMeterHeaderWritten) and writes them as two separate steps. So one thread can claim the header while the other thread's header-less status line reaches stderr first. Fix: wrap StartRequest's body and ReportTransferDone in lock (gate), so every call of writeLive, with its header claim and its write, is serialised under the one lock. Add a focused unit test in Curl.Engine.UnitTests (ADR-0482): use a FakeTimeProvider-style TimeProvider whose timer callback fires while ReportTransferStarted runs, and assert that the live writer never receives a status line before the call that carries the header. Add a Curl.Console.UnitTests case asserting that the header lines are the first progress bytes on stderr when a tick lands at transfer start.

## Acceptance criteria

- [ ] `behaviour:test344`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-18: Created.
- 2026-12-18: touches narrowed from whole projects to the files GF-0159 names, so it can run beside other Engine and Console tasks.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 7f0ae169 1fd5de8c 28346828.
