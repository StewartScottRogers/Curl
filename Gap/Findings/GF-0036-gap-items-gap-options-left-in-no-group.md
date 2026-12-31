---
id: GF-0036
title: Gap items gap-options left in no group
area: options
platform: windows
key: options:ungrouped
severity: Low
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-11_1826
regression: true
items: [options:--dns-interface, options:--dns-ipv4-addr, options:--dns-ipv6-addr, options:--dns-servers, options:--ech, options:--proxy-http3:no-form]
touches: []
task: BL-6736
tasks: [BL-1829, BL-1974, BL-6736]
---
# GF-0036 - Gap items gap-options left in no group

## Summary

Gap items in options that no analyst group covered, kept so no gap is dropped.

## Evidence

- options:--dns-interface: expected exit 2: curl: option --dns-interface: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information, actual exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information; curl --dns-interface x
- options:--dns-ipv4-addr: expected exit 2: curl: option --dns-ipv4-addr: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information, actual exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information; curl --dns-ipv4-addr x
- options:--dns-ipv6-addr: expected exit 2: curl: option --dns-ipv6-addr: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information, actual exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information; curl --dns-ipv6-addr x
- options:--dns-servers: expected exit 2: curl: option --dns-servers: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information, actual exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information; curl --dns-servers x
- options:--ech: expected exit 2: curl: option --ech: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information, actual exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information; curl --ech x
- options:--proxy-http3:no-form: expected exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information, actual exit 2: curl: option --no-proxy-http3: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information; curl --no-proxy-http3

## Suggestion

Group these items under their causes in the next gap-options report.

## Measurements

- 2026-10-08_1640: 6 of 6 items are gaps.
- 2026-10-08_2029: 6 of 6 items are gaps.
- 2026-10-10_0657: 5 of 6 items are gaps.
- 2026-10-11_0936: 0 of 6 items are gaps.
- 2026-10-11_1950: 0 of 6 items are gaps.
- 2026-10-12_0951: 0 of 6 items are gaps.
- 2026-10-12_2042: 0 of 6 items are gaps.
- 2026-10-13_1406: 0 of 6 items are gaps.
- 2026-10-14_0904: 0 of 6 items are gaps.
- 2026-10-15_0304: 0 of 6 items are gaps.
- 2026-10-15_0543: 0 of 6 items are gaps.
- 2026-10-15_0751: 0 of 6 items are gaps.
- 2026-10-15_1657: 0 of 6 items are gaps.
- 2026-10-17_2225: 0 of 6 items are gaps.
- 2026-10-19_0804: 0 of 6 items are gaps.
- 2026-10-19_1329: 0 of 6 items are gaps.
- 2026-10-22_0148: 0 of 6 items are gaps.
- 2026-10-23_1637: 0 of 6 items are gaps.
- 2026-10-25_1542: 0 of 6 items are gaps.
- 2026-10-30_2103: 0 of 6 items are gaps.
- 2026-10-31_1828: 0 of 6 items are gaps.
- 2026-11-02_0859: 0 of 6 items are gaps.
- 2026-11-03_1616: 0 of 6 items are gaps.
- 2026-11-14_0201: 0 of 6 items are gaps.
- 2026-11-15_1929: 0 of 6 items are gaps.
- 2026-12-02_1655: 0 of 6 items are gaps.
- 2026-12-03_1440: 0 of 6 items are gaps.
- 2026-12-03_1618: 0 of 6 items are gaps.
- 2026-12-03_1909: 0 of 6 items are gaps.
- 2026-12-03_2150: 0 of 6 items are gaps.
- 2026-12-06_1618: 0 of 6 items are gaps.
- 2026-12-06_1744: 0 of 6 items are gaps.
- 2026-12-11_1627: 1 of 6 items are gaps.
- 2026-12-11_1826: 0 of 6 items are gaps.
- 2026-12-16_1923: 0 of 6 items are gaps.
- 2026-12-17_1320: 0 of 6 items are gaps.
- 2026-12-18_1134: 0 of 6 items are gaps.
- 2026-12-18_2049: 0 of 6 items are gaps.
- 2026-12-28_2044: 0 of 6 items are gaps.
- 2026-12-31_0906: 0 of 6 items are gaps.

## Log

- 2026-10-08_1640: Opened for items gap-options left in no group.
- 2026-10-08_1731: Filed BL-1829.
- 2026-10-10_0756: Filed BL-1974.
- 2026-10-11_0936: Closed: run 2026-10-11_0936 measured every item as match or excluded.
- 2026-12-11_1627: Reopened as a regression: run 2026-12-11_1627 measured options:--proxy-http3:no-form as gap again on windows.
- 2026-12-11_1822: Filed BL-6736.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
