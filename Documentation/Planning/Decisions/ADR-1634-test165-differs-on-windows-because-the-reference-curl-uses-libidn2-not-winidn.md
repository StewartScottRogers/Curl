# ADR-1634: Gap case test165 differs on Windows because the reference curl uses libidn2, not WinIDN

Status: Accepted. Decided by Claude under Stewart's delegation.

## Context

Windows gap run 2026-12-11_1826 scored 2927 of 2928. The one gap is upstream case test165 (HTTP over a proxy with the IDN host `www.große.de`). The reference, PortableGit's curl 8.23.0 (Schannel, built with libidn2), sends `GET http://www.xn--groe-xna.de/page/165` (non-transitional UTS #46, ß kept). Curl on Windows sends `GET http://www.grosse.de/page/165`. Linux and macOS measure test165 as a match.

Windows' own System32 curl 8.23.0 (Schannel, WinIDN) maps ß to `ss`, as Curl on Windows does. ADR-1570 (STD-367, BL-6553) made that deliberate: on Windows `CurlUrlHostNameMapping.Map` is transitional, because the Schannel build of curl the platform ships uses WinIDN. ADR-1607 and STD-433 record the same pattern for hyphen rules.

## Decision

Curl's Windows path is correct under ADR-1570 and stays as it is. The gap is a difference between two Windows builds of curl 8.23.0 (libidn2 in the reference, WinIDN in the platform's own), not a Curl defect. Windows excludes `behaviour:test165` with reason `decided:ADR-1634`. The exclusion line, for `Gap/Baselines/platform-exclusions.json` (landed by an interactive session through a branch from master, as Gap/ is guarded):

`{ "key": "behaviour:test165", "platform": "windows", "reason": "decided:ADR-1634" },`

## Consequences

No product change. Linux and macOS keep measuring test165 against libidn2 and stay non-transitional. If the reference on Windows becomes a WinIDN build, the exclusion can be dropped.
