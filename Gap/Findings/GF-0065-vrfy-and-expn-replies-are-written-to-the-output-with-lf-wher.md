---
id: GF-0065
title: VRFY and EXPN replies are written to the output with LF where curl writes the server's CR LF
area: behaviour
platform: windows
key: behaviour:smtp-command-reply-written-without-cr
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-10_0657
closed: 2026-10-11_0936
regression: false
items: [behaviour:test924, behaviour:test925, behaviour:test927, behaviour:test950]
touches: [Curl.Protocol.Smtp.UnitLibrary, Curl.Protocol.Smtp.UnitTests, Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
task: BL-1995
tasks: [BL-1995]
---
# GF-0065 - VRFY and EXPN replies are written to the output with LF where curl writes the server's CR LF

## Summary

Curl differs from upstream curl in behaviour: VRFY and EXPN replies are written to the output with LF where curl writes the server's CR LF.

## Evidence

Every item expects 'upstream test<N> passes'. test924 (--mail-rcpt smith, <data crlf="yes">): 'the --output file against <reply><data> differs at byte 33 (line 1): expected "553-Ambiguous; Possibilities are:\r\n", got "553-Ambiguous; Possibilities are:\n"'. test925 (252 reply), 927 (-X EXPN) and 950 (--request VRFY) are the same. ADR-0135 point 4 says each line goes out 'with its line end as it arrives'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 924,925,927,950

## Suggestion

Find which side drops the CR. If Curl.Protocol.Smtp.UnitLibrary's SmtpCommandTransfer writes the reply lines with LF, write each with the CR LF it arrived with. If Curl.Conformance.UnitLibrary's SmtpResponder sends a crlf="yes" <data> part with bare LF, send it with CR LF, as upstream's ftpserver.pl does. Pin it in the matching .UnitTests. Explained by ADR-0135: line ends are passed through as they arrive, so the gap stands until the bytes match.

## Measurements

- 2026-10-10_0657: 4 of 4 items are gaps.
- 2026-10-11_0936: 0 of 4 items are gaps.
- 2026-10-11_1950: 0 of 4 items are gaps.
- 2026-10-12_0951: 0 of 4 items are gaps.
- 2026-10-12_2042: 0 of 4 items are gaps.
- 2026-10-13_1406: 0 of 4 items are gaps.
- 2026-10-14_0904: 0 of 4 items are gaps.
- 2026-10-15_0304: 0 of 4 items are gaps.
- 2026-10-15_0543: 0 of 4 items are gaps.
- 2026-10-15_0751: 0 of 4 items are gaps.
- 2026-10-15_1657: 0 of 4 items are gaps.
- 2026-10-17_2225: 0 of 4 items are gaps.
- 2026-10-19_0804: 0 of 4 items are gaps.
- 2026-10-19_1329: 0 of 4 items are gaps.
- 2026-10-22_0148: 0 of 4 items are gaps.
- 2026-10-23_1637: 0 of 4 items are gaps.
- 2026-10-25_1542: 0 of 4 items are gaps.
- 2026-10-30_2103: 0 of 4 items are gaps.
- 2026-10-31_1828: 0 of 4 items are gaps.
- 2026-11-02_0859: 0 of 4 items are gaps.
- 2026-11-03_1616: 0 of 4 items are gaps.
- 2026-11-14_0201: 0 of 4 items are gaps.
- 2026-11-15_1929: 0 of 4 items are gaps.
- 2026-12-02_1655: 0 of 4 items are gaps.
- 2026-12-03_1440: 0 of 4 items are gaps.
- 2026-12-03_1618: 0 of 4 items are gaps.
- 2026-12-03_1909: 0 of 4 items are gaps.
- 2026-12-03_2150: 0 of 4 items are gaps.
- 2026-12-06_1618: 0 of 4 items are gaps.
- 2026-12-06_1744: 0 of 4 items are gaps.
- 2026-12-11_1627: 0 of 4 items are gaps.
- 2026-12-11_1826: 0 of 4 items are gaps.
- 2026-12-16_1923: 0 of 4 items are gaps.
- 2026-12-17_1320: 0 of 4 items are gaps.
- 2026-12-18_1134: 0 of 4 items are gaps.
- 2026-12-18_2049: 0 of 4 items are gaps.
- 2026-12-28_2044: 0 of 4 items are gaps.
- 2026-12-31_0906: 0 of 4 items are gaps.

## Log

- 2026-10-10_0657: Opened by gap-behaviour.
- 2026-10-10_0756: Filed BL-1995.
- 2026-10-11_0936: Closed: run 2026-10-11_0936 measured every item as match or excluded.
