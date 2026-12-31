---
id: GF-0042
title: --create-dirs does not create the --dump-header file's folder, so the transfer fails with exit 23 before any request
area: behaviour
platform: windows
key: behaviour:dump-header-ignores-create-dirs
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_2029
closed: 2026-10-10_0657
regression: false
items: [behaviour:test3031]
touches: [Curl.Console, Curl.Console.UnitTests]
task: BL-1852
tasks: [BL-1852]
---
# GF-0042 - --create-dirs does not create the --dump-header file's folder, so the transfer fails with exit 23 before any request

## Summary

Curl differs from upstream curl in behaviour: --create-dirs does not create the --dump-header file's folder, so the transfer fails with exit 23 before any request.

## Evidence

Measured: test3031 expected 'upstream test3031 passes', actual '<verify><protocol> differs at byte 0 (line 1): expected "GET /this/is/the/3031 HTTP/1.1\r\n", got the end'. The command is --dump-header %PWD/%LOGDIR/tmp/out.txt --create-dirs. Reran on 6383c570 with the same result. Run directly, curl.exe -sS --dump-header <scratch>/tmp/out.txt --create-dirs http://127.0.0.1:1/x prints 'curl: Failed to open <scratch>/tmp/out.txt' and 'curl: (23) Failed writing received data to disk/application', and does not create tmp/. Reproduce from the repository root: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" Z:/repos/Curl.gap/2026-10-08_2029/scratch-gap-behaviour/raw.json 3031

## Suggestion

In Curl.Console's CurlCommandRunner.TransferWithHeaderFileAsync, when options.CreateDirectories is set, create the -D file's missing parent folders before fileSystem.OpenForWriteAsync. Use the creator the -o path already uses for --create-dirs, with its errno-worded failure. Then the request is sent and the headers land in the new file, as upstream test3031 expects.

## Measurements

- 2026-10-08_2029: 1 of 1 items are gaps.
- 2026-10-10_0657: 0 of 1 items are gaps.
- 2026-10-11_0936: 0 of 1 items are gaps.
- 2026-10-11_1950: 0 of 1 items are gaps.
- 2026-10-12_0951: 0 of 1 items are gaps.
- 2026-10-12_2042: 0 of 1 items are gaps.
- 2026-10-13_1406: 0 of 1 items are gaps.
- 2026-10-14_0904: 0 of 1 items are gaps.
- 2026-10-15_0304: 0 of 1 items are gaps.
- 2026-10-15_0543: 0 of 1 items are gaps.
- 2026-10-15_0751: 0 of 1 items are gaps.
- 2026-10-15_1657: 0 of 1 items are gaps.
- 2026-10-17_2225: 0 of 1 items are gaps.
- 2026-10-19_0804: 0 of 1 items are gaps.
- 2026-10-19_1329: 0 of 1 items are gaps.
- 2026-10-22_0148: 0 of 1 items are gaps.
- 2026-10-23_1637: 0 of 1 items are gaps.
- 2026-10-25_1542: 0 of 1 items are gaps.
- 2026-10-30_2103: 0 of 1 items are gaps.
- 2026-10-31_1828: 0 of 1 items are gaps.
- 2026-11-02_0859: 0 of 1 items are gaps.
- 2026-11-03_1616: 0 of 1 items are gaps.
- 2026-11-14_0201: 0 of 1 items are gaps.
- 2026-11-15_1929: 0 of 1 items are gaps.
- 2026-12-02_1655: 0 of 1 items are gaps.
- 2026-12-03_1440: 0 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 0 of 1 items are gaps.
- 2026-12-06_1744: 0 of 1 items are gaps.
- 2026-12-11_1627: 0 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-10-08_2029: Opened by gap-behaviour.
- 2026-10-08_2131: Filed BL-1852.
- 2026-10-10_0657: Closed: run 2026-10-10_0657 measured every item as match or excluded.
