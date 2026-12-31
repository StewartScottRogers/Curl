---
id: GF-0114
title: scp and sftp exit 2 where the reference exits 7 when the host refuses the connection
area: protocols
platform: windows
key: protocols:ssh-exit-code
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-11_1826
regression: true
items: [protocols:scp, protocols:sftp]
touches: [Curl.Original.Protocol.Ssh.UnitLibrary, Curl.Original.Protocol.Ssh.UnitTests]
task: BL-6737
tasks: [BL-6267, BL-6737]
---
# GF-0114 - scp and sftp exit 2 where the reference exits 7 when the host refuses the connection

## Summary

Curl differs from upstream curl in protocols: scp and sftp exit 2 where the reference exits 7 when the host refuses the connection.

## Evidence

Measured on windows at candidate 3795412497ff52af21ebee87f9469dd5e130ff95 against curl 8.23.0 (Schannel, libssh2/1.11.1). Both schemes are listed by Curl's curl -V. Reference: 'curl scp://127.0.0.1:1/' and 'curl sftp://127.0.0.1:1/' exit 7. Curl: both exit 2 (CURLE_FAILED_INIT). Reproduce from the repository root: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap

## Suggestion

Find where the console path returns CURLE_FAILED_INIT for an scp or sftp URL and return CURLE_COULDNT_CONNECT (7) for a refused connection, as the reference does. Connection failures belong to the SSH protocol library: Curl.Original.Protocol.Ssh.UnitLibrary, with a focused test in Curl.Original.Protocol.Ssh.UnitTests that refuses 127.0.0.1:1 and expects exit 7 for both schemes. The exact seam is not yet located; the fixer confirms it before changing it.

## Measurements

- 2026-12-02_1655: 2 of 2 items are gaps.
- 2026-12-03_1440: 0 of 2 items are gaps.
- 2026-12-03_1618: 0 of 2 items are gaps.
- 2026-12-03_1909: 0 of 2 items are gaps.
- 2026-12-03_2150: 0 of 2 items are gaps.
- 2026-12-06_1618: 0 of 2 items are gaps.
- 2026-12-06_1744: 0 of 2 items are gaps.
- 2026-12-11_1627: 2 of 2 items are gaps.
- 2026-12-11_1826: 0 of 2 items are gaps.
- 2026-12-16_1923: 0 of 2 items are gaps.
- 2026-12-17_1320: 0 of 2 items are gaps.
- 2026-12-18_1134: 0 of 2 items are gaps.
- 2026-12-18_2049: 0 of 2 items are gaps.
- 2026-12-28_2044: 0 of 2 items are gaps.
- 2026-12-31_0906: 0 of 2 items are gaps.

## Log

- 2026-12-02_1655: Opened by gap-protocols.
- 2026-12-02_1821: Filed BL-6267.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
- 2026-12-11_1627: Reopened as a regression: run 2026-12-11_1627 measured protocols:scp, protocols:sftp as gap again on windows.
- 2026-12-11_1822: Filed BL-6737.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
