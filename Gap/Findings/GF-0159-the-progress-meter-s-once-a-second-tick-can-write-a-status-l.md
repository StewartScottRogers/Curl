---
id: GF-0159
title: The progress meter's once-a-second tick can write a status line before the meter's header lines
area: behaviour
platform: windows
key: behaviour:progress-meter-tick-races-transfer-start
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-18_2049
closed: 2026-12-28_2044
regression: false
items: [behaviour:test344]
touches: [Curl.Engine.UnitLibrary, Curl.Engine.UnitTests, Curl.Console, Curl.Console.UnitTests]
task: BL-6920
tasks: [BL-6920]
---
# GF-0159 - The progress meter's once-a-second tick can write a status line before the meter's header lines

## Summary

Curl differs from upstream curl in behaviour: The progress meter's once-a-second tick can write a status line before the meter's header lines.

## Evidence

behaviour:test344 (GET with --etag-compare and --etag-save naming a file that does not exist) passed in-process, but the reference cross-check found a difference. Expected 'reference curl exits 0; stdout 0 bytes: ', actual 'stderr differs'. Both binaries exit 0 and send the same request bytes (User-Agent: curl/8.24.0, If-None-Match: ""). Only stderr differs. After the two 'Warning: Failed to open ...etag344' lines, the reference writes '  % Total    % Received ...' then '  Dload  Upload ...' then the status lines. Curl first writes '\r  0      0   0      0   0      0      0      0           00:01              0' with no header in front of it, then the two header lines, then the zero status line. The recordings are in C:\curl-crosscheck\recorded\344\{reference,curl}\stderr.txt. Curl took 3624 ms and the reference 379 ms (timing.json), so Curl's one-second tick fired around the moment the transfer started. Reproduce from the repository root (the difference is timing-dependent and may need several runs): powershell -NoProfile -File Record-CurlExchange.ps1 -Port 18990 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\nContent-Type: text/html\r\n\r\n' -CurlArgs 'http://127.0.0.1:18990/344','--etag-compare','etag344','--etag-save','etag344' -OutDirectory $env:TEMP\t344 -Curl <tree>\Hosts\Curl\Curl.Console\bin\Release\net10.0\curl.exe, then look at $env:TEMP\t344\stderr.txt. The cross-check itself: Gap\Tools\Measure-ReferenceCrossCheck.ps1 run on the run's work-windows\behaviour-unchecked.json.

## Suggestion

In Curl.Engine.UnitLibrary, TransferProgressRecorder.StartRequest (reached from ReportTransferStarted, ReportRequestRetried and ReportRequestResentOnFreshConnection) and ReportTransferDone do not take the gate lock. ReportTimePassed, ReportDownloaded, ReportUploaded, ReportProxyConnectSent and Finish all do. The ticker that the constructor starts can therefore run ReportTimePassed on another thread while StartRequest is setting HasTransferStarted and calling WriteLive. The runner's live writer, CurlCommandRunner.WriteProgressMeterLive in Hosts/Curl/Curl.Console/CurlCommandRunner.ProgressMeter.cs, claims the header lines (TakeProgressMeterHeaderLines sets ProgressMeterHeaderWritten) and writes them as two separate steps. So one thread can claim the header while the other thread's header-less status line reaches stderr first. Fix: wrap StartRequest's body and ReportTransferDone in lock (gate), so every call of writeLive, with its header claim and its write, is serialised under the one lock. Add a focused unit test in Curl.Engine.UnitTests (ADR-0482): use a FakeTimeProvider-style TimeProvider whose timer callback fires while ReportTransferStarted runs, and assert that the live writer never receives a status line before the call that carries the header. Add a Curl.Console.UnitTests case asserting that the header lines are the first progress bytes on stderr when a tick lands at transfer start.

## Measurements

- 2026-12-18_2049: 1 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-18_2049: Opened by gap-behaviour.
- 2026-12-18_2237: Filed BL-6920.
- 2026-12-28_2044: Closed: run 2026-12-28_2044 measured every item as match or excluded on windows.
