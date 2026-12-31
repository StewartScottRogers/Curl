---
id: GF-0005
title: With --anyauth or --proxy-anyauth, a -T upload or -F form that draws a 401/407 is never resent with credentials
area: behaviour
platform: windows
key: behaviour:auth-retry-not-sent-for-upload-or-form-body
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-06_1744
regression: true
items: [behaviour:test154, behaviour:test155, behaviour:test258, behaviour:test259, behaviour:test1030, behaviour:test1071, behaviour:test1075]
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
task: BL-6303
tasks: [BL-1798, BL-2001, BL-2074, BL-6303]
---
# GF-0005 - With --anyauth or --proxy-anyauth, a -T upload or -F form that draws a 401/407 is never resent with credentials

## Summary

Curl differs from upstream curl in behaviour: With --anyauth or --proxy-anyauth, a -T upload or -F form that draws a 401/407 is never resent with credentials.

## Evidence

Every item expects 'upstream test<N> passes'. test1030 actual: <verify><protocol> differs at byte 187 (line 11): expected 'PUT /1030 HTTP/1.1', got the end. test1071, test1075, test154 and test155 have the same shape. test259: expected 'Content-Disposition: form-data; name="name"', got the end. test258: expected 'POST http://remotehost:54321/we/want/258 HTTP/1.1', got the end. The reference curl exits 0 on test1075. test1030's 401 keeps the connection alive, so this is not the closed-connection cause. Cause in code: HttpProtocolHandler.RetryAuthorizationAsync answers only when MayRetry holds ('only when its body can be sent again'). The -T file body and the multipart body that were already sent in full are not treated as rewindable, so RetryOfAsync returns no retry. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1030,1075,259

## Suggestion

In Curl.Protocol.Http.UnitLibrary, make HttpProtocolHandler.MayRetry and the upload rewind (TryRewindUpload / HttpRequestBodyWriter) treat a -T file and a -F multipart body as rewindable. Then a 401 under --anyauth, or a 407 under --proxy-anyauth, resends the PUT or POST with the picked scheme's credentials and the whole body, as upstream tests/data/test1030 and test259 expect.

## Measurements

- 2026-10-08_1640: 7 of 7 items are gaps.
- 2026-10-08_2029: 5 of 7 items are gaps.
- 2026-10-10_0657: 4 of 7 items are gaps.
- 2026-10-11_0936: 3 of 7 items are gaps.
- 2026-10-11_1950: 1 of 7 items are gaps.
- 2026-10-12_0951: 1 of 7 items are gaps.
- 2026-10-12_2042: 1 of 7 items are gaps.
- 2026-10-13_1406: 0 of 7 items are gaps.
- 2026-10-14_0904: 0 of 7 items are gaps.
- 2026-10-15_0304: 0 of 7 items are gaps.
- 2026-10-15_0543: 0 of 7 items are gaps.
- 2026-10-15_0751: 0 of 7 items are gaps.
- 2026-10-15_1657: 0 of 7 items are gaps.
- 2026-10-17_2225: 0 of 7 items are gaps.
- 2026-10-19_0804: 0 of 7 items are gaps.
- 2026-10-19_1329: 0 of 7 items are gaps.
- 2026-10-22_0148: 0 of 7 items are gaps.
- 2026-10-23_1637: 0 of 7 items are gaps.
- 2026-10-25_1542: 0 of 7 items are gaps.
- 2026-10-30_2103: 0 of 7 items are gaps.
- 2026-10-31_1828: 0 of 7 items are gaps.
- 2026-11-02_0859: 0 of 7 items are gaps.
- 2026-11-03_1616: 0 of 7 items are gaps.
- 2026-11-14_0201: 0 of 7 items are gaps.
- 2026-11-15_1929: 0 of 7 items are gaps.
- 2026-12-02_1655: 0 of 7 items are gaps.
- 2026-12-03_1440: 1 of 7 items are gaps.
- 2026-12-03_1618: 0 of 7 items are gaps.
- 2026-12-03_1909: 0 of 7 items are gaps.
- 2026-12-03_2150: 0 of 7 items are gaps.
- 2026-12-06_1618: 1 of 7 items are gaps.
- 2026-12-06_1744: 0 of 7 items are gaps.
- 2026-12-11_1627: 0 of 7 items are gaps.
- 2026-12-11_1826: 0 of 7 items are gaps.
- 2026-12-16_1923: 0 of 7 items are gaps. 1 not in this run's measurement.
- 2026-12-17_1320: 0 of 7 items are gaps. 1 not in this run's measurement.
- 2026-12-18_1134: 0 of 7 items are gaps. 1 not in this run's measurement.
- 2026-12-18_2049: 0 of 7 items are gaps. 1 not in this run's measurement.
- 2026-12-28_2044: 0 of 7 items are gaps. 1 not in this run's measurement.
- 2026-12-31_0906: 0 of 7 items are gaps. 1 not in this run's measurement.

## Log

- 2026-10-08_1640: Opened by gap-behaviour.
- 2026-10-08_1731: Filed BL-1798.
- 2026-10-10_0756: Filed BL-2001.
- 2026-10-11_1029: Filed BL-2074.
- 2026-10-13_1406: Closed: run 2026-10-13_1406 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test1075 as gap again on windows.
- 2026-12-03_1554: Filed BL-6303.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test1075 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
