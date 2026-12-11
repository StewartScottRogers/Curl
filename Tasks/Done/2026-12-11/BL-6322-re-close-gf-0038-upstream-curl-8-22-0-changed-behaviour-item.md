---
id: BL-6322
title: Re-close GF-0038: Upstream curl 8.22.0 changed behaviour items
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6322 — Re-close GF-0038: Upstream curl 8.22.0 changed behaviour items

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0038 (Upstream curl 8.22.0 changed behaviour items), so a later gap analysis measures each of `behaviour:test1062`, `behaviour:test1088`, `behaviour:test1113`, `behaviour:test1133`, `behaviour:test1136`, `behaviour:test1177`, `behaviour:test1253`, `behaviour:test1255`, `behaviour:test1309`, `behaviour:test1315`, `behaviour:test1396`, `behaviour:test1398`, `behaviour:test1462`, `behaviour:test1479`, `behaviour:test1498`, `behaviour:test1538`, `behaviour:test1554`, `behaviour:test1557`, `behaviour:test1560`, `behaviour:test1609`, `behaviour:test1616`, `behaviour:test162`, `behaviour:test1625`, `behaviour:test1627`, `behaviour:test1641`, `behaviour:test1642`, `behaviour:test1677`, `behaviour:test1678`, `behaviour:test1712`, `behaviour:test1740`, `behaviour:test1741`, `behaviour:test1961`, `behaviour:test1978`, `behaviour:test1985`, `behaviour:test2010`, `behaviour:test2039`, `behaviour:test2052`, `behaviour:test2054`, `behaviour:test2055`, `behaviour:test2057`, `behaviour:test2059`, `behaviour:test2064`, `behaviour:test2067`, `behaviour:test2072`, `behaviour:test2087`, `behaviour:test2093`, `behaviour:test2094`, `behaviour:test2100`, `behaviour:test2109`, `behaviour:test2110`, `behaviour:test2113`, `behaviour:test2114`, `behaviour:test2115`, `behaviour:test2116`, `behaviour:test2117`, `behaviour:test2118`, `behaviour:test2119`, `behaviour:test2305`, `behaviour:test2311`, `behaviour:test2318`, `behaviour:test234`, `behaviour:test2349`, `behaviour:test2397`, `behaviour:test2405`, `behaviour:test2407`, `behaviour:test2414`, `behaviour:test258`, `behaviour:test2606`, `behaviour:test2885`, `behaviour:test3002`, `behaviour:test3003`, `behaviour:test3004`, `behaviour:test3005`, `behaviour:test3006`, `behaviour:test3023`, `behaviour:test311`, `behaviour:test316`, `behaviour:test320`, `behaviour:test3203`, `behaviour:test321`, `behaviour:test3211`, `behaviour:test322`, `behaviour:test3223`, `behaviour:test3224`, `behaviour:test3225`, `behaviour:test3226`, `behaviour:test3227`, `behaviour:test3228`, `behaviour:test3229`, `behaviour:test3302`, `behaviour:test3303`, `behaviour:test3304`, `behaviour:test3306`, `behaviour:test345`, `behaviour:test409`, `behaviour:test433`, `behaviour:test459`, `behaviour:test467`, `behaviour:test485`, `behaviour:test5000`, `behaviour:test5001`, `behaviour:test5002`, `behaviour:test5003`, `behaviour:test5004`, `behaviour:test5005`, `behaviour:test5006`, `behaviour:test5007`, `behaviour:test5008`, `behaviour:test5009`, `behaviour:test5010`, `behaviour:test5011`, `behaviour:test5012`, `behaviour:test5013`, `behaviour:test5014`, `behaviour:test5015`, `behaviour:test5016`, `behaviour:test5017`, `behaviour:test5018`, `behaviour:test5019`, `behaviour:test5020`, `behaviour:test5021`, `behaviour:test5022`, `behaviour:test5023`, `behaviour:test5024`, `behaviour:test5025`, `behaviour:test5026`, `behaviour:test5027`, `behaviour:test5028`, `behaviour:test529`, `behaviour:test546`, `behaviour:test550`, `behaviour:test557`, `behaviour:test565`, `behaviour:test574`, `behaviour:test644`, `behaviour:test687`, `behaviour:test688`, `behaviour:test716`, `behaviour:test73`, `behaviour:test739`, `behaviour:test798`, `behaviour:test838`, `behaviour:test845`, `behaviour:test884`, `behaviour:test890`, `behaviour:test91`, `behaviour:test943`, `behaviour:test949`, `behaviour:test956`, `behaviour:test958`, `behaviour:test964` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0038 ([BL-2160]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0038, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: 8.22.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1062`, `behaviour:test1088`, `behaviour:test1113`, `behaviour:test1133`, `behaviour:test1136`, `behaviour:test1177`, `behaviour:test1253`, `behaviour:test1255`, `behaviour:test1309`, `behaviour:test1315`, `behaviour:test1396`, `behaviour:test1398`, `behaviour:test1462`, `behaviour:test1479`, `behaviour:test1498`, `behaviour:test1538`, `behaviour:test1554`, `behaviour:test1557`, `behaviour:test1560`, `behaviour:test1609`, `behaviour:test1616`, `behaviour:test162`, `behaviour:test1625`, `behaviour:test1627`, `behaviour:test1641`, `behaviour:test1642`, `behaviour:test1677`, `behaviour:test1678`, `behaviour:test1712`, `behaviour:test1740`, `behaviour:test1741`, `behaviour:test1961`, `behaviour:test1978`, `behaviour:test1985`, `behaviour:test2010`, `behaviour:test2039`, `behaviour:test2052`, `behaviour:test2054`, `behaviour:test2055`, `behaviour:test2057`, `behaviour:test2059`, `behaviour:test2064`, `behaviour:test2067`, `behaviour:test2072`, `behaviour:test2087`, `behaviour:test2093`, `behaviour:test2094`, `behaviour:test2100`, `behaviour:test2109`, `behaviour:test2110`, `behaviour:test2113`, `behaviour:test2114`, `behaviour:test2115`, `behaviour:test2116`, `behaviour:test2117`, `behaviour:test2118`, `behaviour:test2119`, `behaviour:test2305`, `behaviour:test2311`, `behaviour:test2318`, `behaviour:test234`, `behaviour:test2349`, `behaviour:test2397`, `behaviour:test2405`, `behaviour:test2407`, `behaviour:test2414`, `behaviour:test258`, `behaviour:test2606`, `behaviour:test2885`, `behaviour:test3002`, `behaviour:test3003`, `behaviour:test3004`, `behaviour:test3005`, `behaviour:test3006`, `behaviour:test3023`, `behaviour:test311`, `behaviour:test316`, `behaviour:test320`, `behaviour:test3203`, `behaviour:test321`, `behaviour:test3211`, `behaviour:test322`, `behaviour:test3223`, `behaviour:test3224`, `behaviour:test3225`, `behaviour:test3226`, `behaviour:test3227`, `behaviour:test3228`, `behaviour:test3229`, `behaviour:test3302`, `behaviour:test3303`, `behaviour:test3304`, `behaviour:test3306`, `behaviour:test345`, `behaviour:test409`, `behaviour:test433`, `behaviour:test459`, `behaviour:test467`, `behaviour:test485`, `behaviour:test5000`, `behaviour:test5001`, `behaviour:test5002`, `behaviour:test5003`, `behaviour:test5004`, `behaviour:test5005`, `behaviour:test5006`, `behaviour:test5007`, `behaviour:test5008`, `behaviour:test5009`, `behaviour:test5010`, `behaviour:test5011`, `behaviour:test5012`, `behaviour:test5013`, `behaviour:test5014`, `behaviour:test5015`, `behaviour:test5016`, `behaviour:test5017`, `behaviour:test5018`, `behaviour:test5019`, `behaviour:test5020`, `behaviour:test5021`, `behaviour:test5022`, `behaviour:test5023`, `behaviour:test5024`, `behaviour:test5025`, `behaviour:test5026`, `behaviour:test5027`, `behaviour:test5028`, `behaviour:test529`, `behaviour:test546`, `behaviour:test550`, `behaviour:test557`, `behaviour:test565`, `behaviour:test574`, `behaviour:test644`, `behaviour:test687`, `behaviour:test688`, `behaviour:test716`, `behaviour:test73`, `behaviour:test739`, `behaviour:test798`, `behaviour:test838`, `behaviour:test845`, `behaviour:test884`, `behaviour:test890`, `behaviour:test91`, `behaviour:test943`, `behaviour:test949`, `behaviour:test956`, `behaviour:test958`, `behaviour:test964`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

- behaviour:test1062: changed in 8.22.0.

- behaviour:test1088: changed in 8.22.0.

- behaviour:test1113: changed in 8.22.0.

- behaviour:test1133: changed in 8.22.0.

- behaviour:test1136: changed in 8.22.0.

- behaviour:test1177: changed in 8.22.0.

- behaviour:test1253: changed in 8.22.0.

- behaviour:test1255: changed in 8.22.0.

- behaviour:test1309: changed in 8.22.0.

- behaviour:test1315: changed in 8.22.0.

- behaviour:test1396: changed in 8.22.0.

- behaviour:test1398: changed in 8.22.0.

- behaviour:test1462: changed in 8.22.0.

- behaviour:test1479: changed in 8.22.0.

- behaviour:test1498: changed in 8.22.0.

- behaviour:test1538: changed in 8.22.0.

- behaviour:test1554: changed in 8.22.0.

- behaviour:test1557: changed in 8.22.0.

- behaviour:test1560: changed in 8.22.0.

- behaviour:test1609: added in 8.22.0.

- behaviour:test1616: changed in 8.22.0.

- behaviour:test162: changed in 8.22.0.

- behaviour:test1625: changed in 8.22.0.

- behaviour:test1627: changed in 8.22.0.

- behaviour:test1641: changed in 8.22.0.

- behaviour:test1642: changed in 8.22.0.

- behaviour:test1677: changed in 8.22.0.

- behaviour:test1678: added in 8.22.0.

- behaviour:test1701: removed in 8.22.0.

- behaviour:test1712: changed in 8.22.0.

- behaviour:test1740: added in 8.22.0.

- behaviour:test1741: added in 8.22.0.

- behaviour:test1961: added in 8.22.0.

- behaviour:test1978: changed in 8.22.0.

- behaviour:test1985: added in 8.22.0.

- behaviour:test2010: changed in 8.22.0.

- behaviour:test2039: changed in 8.22.0.

- behaviour:test2052: changed in 8.22.0.

- behaviour:test2054: changed in 8.22.0.

- behaviour:test2055: changed in 8.22.0.

- behaviour:test2057: changed in 8.22.0.

- behaviour:test2059: changed in 8.22.0.

- behaviour:test2064: changed in 8.22.0.

- behaviour:test2067: changed in 8.22.0.

- behaviour:test2072: changed in 8.22.0.

- behaviour:test2087: changed in 8.22.0.

- behaviour:test2093: added in 8.22.0.

- behaviour:test2094: added in 8.22.0.

- behaviour:test2100: changed in 8.22.0.

- behaviour:test2109: added in 8.22.0.

- behaviour:test2110: added in 8.22.0.

- behaviour:test2113: added in 8.22.0.

- behaviour:test2114: added in 8.22.0.

- behaviour:test2115: added in 8.22.0.

- behaviour:test2116: added in 8.22.0.

- behaviour:test2117: added in 8.22.0.

- behaviour:test2118: added in 8.22.0.

- behaviour:test2119: added in 8.22.0.

- behaviour:test2305: added in 8.22.0.

- behaviour:test2311: changed in 8.22.0.

- behaviour:test2318: added in 8.22.0.

- behaviour:test234: changed in 8.22.0.

- behaviour:test2349: added in 8.22.0.

- behaviour:test2397: added in 8.22.0.

- behaviour:test2405: changed in 8.22.0.

- behaviour:test2407: changed in 8.22.0.

- behaviour:test2414: added in 8.22.0.

- behaviour:test258: changed in 8.22.0.

- behaviour:test2606: added in 8.22.0.

- behaviour:test2885: added in 8.22.0.

- behaviour:test3002: changed in 8.22.0.

- behaviour:test3003: changed in 8.22.0.

- behaviour:test3004: changed in 8.22.0.

- behaviour:test3005: changed in 8.22.0.

- behaviour:test3006: changed in 8.22.0.

- behaviour:test3023: changed in 8.22.0.

- behaviour:test311: changed in 8.22.0.

- behaviour:test316: changed in 8.22.0.

- behaviour:test320: changed in 8.22.0.

- behaviour:test3203: changed in 8.22.0.

- behaviour:test321: changed in 8.22.0.

- behaviour:test3211: changed in 8.22.0.

- behaviour:test322: changed in 8.22.0.

- behaviour:test3223: added in 8.22.0.

- behaviour:test3224: added in 8.22.0.

- behaviour:test3225: added in 8.22.0.

- behaviour:test3226: added in 8.22.0.

- behaviour:test3227: added in 8.22.0.

- behaviour:test3228: added in 8.22.0.

- behaviour:test3229: added in 8.22.0.

- behaviour:test323: removed in 8.22.0.

- behaviour:test324: removed in 8.22.0.

- behaviour:test3302: changed in 8.22.0.

- behaviour:test3303: changed in 8.22.0.

- behaviour:test3304: changed in 8.22.0.

- behaviour:test3306: added in 8.22.0.

- behaviour:test345: changed in 8.22.0.

- behaviour:test409: added in 8.22.0.

- behaviour:test433: changed in 8.22.0.

- behaviour:test459: changed in 8.22.0.

- behaviour:test467: changed in 8.22.0.

- behaviour:test485: changed in 8.22.0.

- behaviour:test5000: added in 8.22.0.

- behaviour:test5001: added in 8.22.0.

- behaviour:test5002: added in 8.22.0.

- behaviour:test5003: added in 8.22.0.

- behaviour:test5004: added in 8.22.0.

- behaviour:test5005: added in 8.22.0.

- behaviour:test5006: added in 8.22.0.

- behaviour:test5007: added in 8.22.0.

- behaviour:test5008: added in 8.22.0.

- behaviour:test5009: added in 8.22.0.

- behaviour:test5010: added in 8.22.0.

- behaviour:test5011: added in 8.22.0.

- behaviour:test5012: added in 8.22.0.

- behaviour:test5013: added in 8.22.0.

- behaviour:test5014: added in 8.22.0.

- behaviour:test5015: added in 8.22.0.

- behaviour:test5016: added in 8.22.0.

- behaviour:test5017: added in 8.22.0.

- behaviour:test5018: added in 8.22.0.

- behaviour:test5019: added in 8.22.0.

- behaviour:test5020: added in 8.22.0.

- behaviour:test5021: added in 8.22.0.

- behaviour:test5022: added in 8.22.0.

- behaviour:test5023: added in 8.22.0.

- behaviour:test5024: added in 8.22.0.

- behaviour:test5025: added in 8.22.0.

- behaviour:test5026: added in 8.22.0.

- behaviour:test5027: added in 8.22.0.

- behaviour:test5028: added in 8.22.0.

- behaviour:test529: changed in 8.22.0.

- behaviour:test546: changed in 8.22.0.

- behaviour:test550: changed in 8.22.0.

- behaviour:test557: changed in 8.22.0.

- behaviour:test565: changed in 8.22.0.

- behaviour:test574: changed in 8.22.0.

- behaviour:test644: changed in 8.22.0.

- behaviour:test687: changed in 8.22.0.

- behaviour:test688: changed in 8.22.0.

- behaviour:test716: changed in 8.22.0.

- behaviour:test73: changed in 8.22.0.

- behaviour:test739: changed in 8.22.0.

- behaviour:test798: changed in 8.22.0.

- behaviour:test838: changed in 8.22.0.

- behaviour:test845: changed in 8.22.0.

- behaviour:test884: changed in 8.22.0.

- behaviour:test890: changed in 8.22.0.

- behaviour:test91: changed in 8.22.0.

- behaviour:test943: changed in 8.22.0.

- behaviour:test949: changed in 8.22.0.

- behaviour:test956: changed in 8.22.0.

- behaviour:test958: changed in 8.22.0.

- behaviour:test964: changed in 8.22.0.

Suggestion, copied from the finding:

Bring these items to Curl when the target moves to 8.22.0.

## Acceptance criteria

- [x] `behaviour:test1062`: Curl answers what curl 8.23.0 answers, `upstream test1062 passes`, so the item measures `match`.
- [x] `behaviour:test1088`: Curl answers what curl 8.23.0 answers, `upstream test1088 passes`, so the item measures `match`.
- [x] `behaviour:test1113`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1133`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1136`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 866 bytes: HTTP/1.1 200 OK\x0ADate: Tue, 09 Nov 2010 14:49:00 GMT\x0AServer: test-server/fake\x0AContent-Length: 4\x0AContent-Type: text/html\x0AFunny-head: yesyes\x0ASet-Cookie: test1=forbidden1; domain=example.ck; path=/;\x0ASet-C`, so the item measures `match`.
- [x] `behaviour:test1177`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1253`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1255`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1309`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1315`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1396`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1398`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1462`: Curl answers what curl 8.23.0 answers, `upstream test1462 passes`, so the item measures `match`.
- [x] `behaviour:test1479`: Curl answers what curl 8.23.0 answers, `upstream test1479 passes`, so the item measures `match`.
- [x] `behaviour:test1498`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1538`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1554`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1557`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1560`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1609`: Curl answers what curl 8.23.0 answers, `upstream test1609 passes`, so the item measures `match`.
- [x] `behaviour:test1616`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test162`: Curl answers what curl 8.23.0 answers, `upstream test162 passes`, so the item measures `match`.
- [x] `behaviour:test1625`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1627`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1641`: Curl answers what curl 8.23.0 answers, `upstream test1641 passes`, so the item measures `match`.
- [x] `behaviour:test1642`: Curl answers what curl 8.23.0 answers, `upstream test1642 passes`, so the item measures `match`.
- [x] `behaviour:test1677`: Curl answers what curl 8.23.0 answers, `upstream test1677 passes`, so the item measures `match`.
- [x] `behaviour:test1678`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1712`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1740`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1741`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1961`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1978`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1985`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2010`: Curl answers what curl 8.23.0 answers, `upstream test2010 passes`, so the item measures `match`.
- [x] `behaviour:test2039`: Curl answers what curl 8.23.0 answers, `upstream test2039 passes`, so the item measures `match`.
- [x] `behaviour:test2052`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 106 bytes: HTTP/1.1 200 OK\x0ADate: Tue, 09 Nov 2010 14:49:00 GMT\x0AContent-Length: 3\x0AContent-Type: text/plain\x0A\x0AOK\x0A1\x0AOK\x0A1\x0A`, so the item measures `match`.
- [x] `behaviour:test2054`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 9 bytes: OK\x0AOK\x0AOK\x0A`, so the item measures `match`.
- [x] `behaviour:test2055`: Curl answers what curl 8.23.0 answers, `upstream test2055 passes`, so the item measures `match`.
- [x] `behaviour:test2057`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2059`: Curl answers what curl 8.23.0 answers, `upstream test2059 passes`, so the item measures `match`.
- [x] `behaviour:test2064`: Curl answers what curl 8.23.0 answers, `upstream test2064 passes`, so the item measures `match`.
- [x] `behaviour:test2067`: Curl answers what curl 8.23.0 answers, `upstream test2067 passes`, so the item measures `match`.
- [x] `behaviour:test2072`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2087`: Curl answers what curl 8.23.0 answers, `upstream test2087 passes`, so the item measures `match`.
- [x] `behaviour:test2093`: Curl answers what curl 8.23.0 answers, `reference curl exits 18; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2094`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2100`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2109`: Curl answers what curl 8.23.0 answers, `upstream test2109 passes`, so the item measures `match`.
- [x] `behaviour:test2110`: Curl answers what curl 8.23.0 answers, `upstream test2110 passes`, so the item measures `match`.
- [x] `behaviour:test2113`: Curl answers what curl 8.23.0 answers, `upstream test2113 passes`, so the item measures `match`.
- [x] `behaviour:test2114`: Curl answers what curl 8.23.0 answers, `upstream test2114 passes`, so the item measures `match`.
- [x] `behaviour:test2115`: Curl answers what curl 8.23.0 answers, `upstream test2115 passes`, so the item measures `match`.
- [x] `behaviour:test2116`: Curl answers what curl 8.23.0 answers, `upstream test2116 passes`, so the item measures `match`.
- [x] `behaviour:test2117`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2118`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2119`: Curl answers what curl 8.23.0 answers, `reference curl exits 61; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2305`: Curl answers what curl 8.23.0 answers, `reference curl exits 23; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2311`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2318`: Curl answers what curl 8.23.0 answers, `upstream test2318 passes`, so the item measures `match`.
- [x] `behaviour:test234`: Curl answers what curl 8.23.0 answers, `upstream test234 passes`, so the item measures `match`.
- [x] `behaviour:test2349`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2397`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2405`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2407`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2414`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test258`: Curl answers what curl 8.23.0 answers, `upstream test258 passes`, so the item measures `match`.
- [x] `behaviour:test2606`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2885`: Curl answers what curl 8.23.0 answers, `upstream test2885 passes`, so the item measures `match`.
- [x] `behaviour:test3002`: Curl answers what curl 8.23.0 answers, `upstream test3002 passes`, so the item measures `match`.
- [x] `behaviour:test3003`: Curl answers what curl 8.23.0 answers, `upstream test3003 passes`, so the item measures `match`.
- [x] `behaviour:test3004`: Curl answers what curl 8.23.0 answers, `upstream test3004 passes`, so the item measures `match`.
- [x] `behaviour:test3005`: Curl answers what curl 8.23.0 answers, `upstream test3005 passes`, so the item measures `match`.
- [x] `behaviour:test3006`: Curl answers what curl 8.23.0 answers, `upstream test3006 passes`, so the item measures `match`.
- [x] `behaviour:test3023`: Curl answers what curl 8.23.0 answers, `upstream test3023 passes`, so the item measures `match`.
- [x] `behaviour:test311`: Curl answers what curl 8.23.0 answers, `upstream test311 passes`, so the item measures `match`.
- [x] `behaviour:test316`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test320`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test3203`: Curl answers what curl 8.23.0 answers, `upstream test3203 passes`, so the item measures `match`.
- [x] `behaviour:test321`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 9 bytes: "remote"\x0A`, so the item measures `match`.
- [x] `behaviour:test3211`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test322`: Curl answers what curl 8.23.0 answers, `upstream test322 passes`, so the item measures `match`.
- [x] `behaviour:test3223`: Curl answers what curl 8.23.0 answers, `upstream test3223 passes`, so the item measures `match`.
- [x] `behaviour:test3224`: Curl answers what curl 8.23.0 answers, `upstream test3224 passes`, so the item measures `match`.
- [x] `behaviour:test3225`: Curl answers what curl 8.23.0 answers, `upstream test3225 passes`, so the item measures `match`.
- [x] `behaviour:test3226`: Curl answers what curl 8.23.0 answers, `upstream test3226 passes`, so the item measures `match`.
- [x] `behaviour:test3227`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3228`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test3229`: Curl answers what curl 8.23.0 answers, `upstream test3229 passes`, so the item measures `match`.
- [x] `behaviour:test3302`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3303`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3304`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3306`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test345`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test409`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test433`: Curl answers what curl 8.23.0 answers, `upstream test433 passes`, so the item measures `match`.
- [x] `behaviour:test459`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test467`: Curl answers what curl 8.23.0 answers, `upstream test467 passes`, so the item measures `match`.
- [x] `behaviour:test485`: Curl answers what curl 8.23.0 answers, `upstream test485 passes`, so the item measures `match`.
- [x] `behaviour:test5000`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5001`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5002`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5003`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5004`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5005`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5006`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5007`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5008`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5009`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5010`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5011`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5012`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5013`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5014`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5015`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5016`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5017`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5018`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5019`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5020`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5021`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5022`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5023`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5024`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5025`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5026`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5027`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5028`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test529`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test546`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test550`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test557`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test565`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test574`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test644`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test687`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test688`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test716`: Curl answers what curl 8.23.0 answers, `upstream test716 passes`, so the item measures `match`.
- [x] `behaviour:test73`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test739`: Curl answers what curl 8.23.0 answers, `upstream test739 passes`, so the item measures `match`.
- [x] `behaviour:test798`: Curl answers what curl 8.23.0 answers, `upstream test798 passes`, so the item measures `match`.
- [x] `behaviour:test838`: Curl answers what curl 8.23.0 answers, `upstream test838 passes`, so the item measures `match`.
- [x] `behaviour:test845`: Curl answers what curl 8.23.0 answers, `upstream test845 passes`, so the item measures `match`.
- [x] `behaviour:test884`: Curl answers what curl 8.23.0 answers, `upstream test884 passes`, so the item measures `match`.
- [x] `behaviour:test890`: Curl answers what curl 8.23.0 answers, `upstream test890 passes`, so the item measures `match`.
- [x] `behaviour:test91`: Curl answers what curl 8.23.0 answers, `upstream test91 passes`, so the item measures `match`.
- [x] `behaviour:test943`: Curl answers what curl 8.23.0 answers, `upstream test943 passes`, so the item measures `match`.
- [x] `behaviour:test949`: Curl answers what curl 8.23.0 answers, `upstream test949 passes`, so the item measures `match`.
- [x] `behaviour:test956`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test958`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test964`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test2305 (request differs at byte 111); test316 (exit code 0, reference 61); test409 (request differs at byte 100). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

## Notes (2026-12-11 lane)

Re-measured with Record-CurlExchange on Windows: test2305 differs only at Accept-Encoding (reference lacks br/zstd), test316 reference exit 61 (no brotli), test409 reference sends the PSL cookie (no PSL). Reference-build artefacts; no product change. Decision: ADR-1624. Exclusion line for the audit branch: `{ "key": "behaviour:test<N>", "platform": "windows", "reason": "decided:ADR-1624" }` for N = 2305, 316, 409. Gap/ not committed here (guarded path). No code changed, so no coverage gate applies.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 3cedc301 33ba20fb 55ab9807 5ccb8750 a85e28c1 674418eb e1eec721 84a631e0 aa04acdf 4654d1e4 00d877d4 ad27cad9 6808459c 0a605aaa 656ba406 b5ca35a2 5cc640e3 73a0d3ef 070c3fc5 99e4d7d7 b3038c74 4e18dfff 1944d056 4cb38a76 04011b4b 739011f6 9eb4e097 7c8ea2ce 846ae89f 250342f3 ddb46164 da6a1ce3 f85bb1bb f6e591ff 2077c0ee ac94bcf9 69b0b07e cd3aa40a 44868da4 7463efc0 5c5184ab 6680d3ec e2b67a74 71fbcaa0 fd8e3c2f 2eab99f7 a26f9c37 53f473a5 cf4ee988 c02019c1 825da344 90964efa 9c92157b 29fcdb8d c2aa3ece e404bcb5 76bbe032 8291542c 21f93779 ed182feb 98515a37 7991bccc 2b247ad2 a2c366e3 7fa113ee 377b51f2 7b63d58c c4886679 6be2c0f5 2da605da 8dc7a720 aacabe53 23905648 4d446f0f a62d00b1 26810277 a358f0ea dc55ae9b 4a11f851 58dd2129 d5e6385b f9779c55 b531851e ddc8571f 1302b774 5b2c7ad1 59109b80 3988aa59 a5bef215 bb75e679 eda41741 37a66069 8b3fa102 aac174b4 1d65a237 497631b3 5469d0ea 8c406e67 075d8015 575cfde0 dda07d10 ec0938fd 235657d5 d1e95450 3de99ca9 97d9b060 4c27a18a 8e9af637 13374fd8 b19b1896 7c6a6727 e5942829 c7546999 a3004bf9 df0e02d5 3f48e028 afd2a3ae 3c5e8397 5359f13c 25bc51c8 dde2d2dd af7ddaf7 d08a1cf6 0fc4cbc5 f84b5f15 f959207a 310a176f d94100e7 9d494faf 7efac1de 9207d9a8 c342912d b5b98634 8e97f15a 40512af5 17b22e7c 71a7d70d 35a75b18 956b0281 177644cd 60eae996 9745edf3 255172c2 c376426f 3ef7751e 99502824 89a83743 b2d0008d 584047d7 831e815b 35b4f2a5 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Reference-build artefacts (no brotli, zstd or PSL in the System32 curl); no product change; ADR-1624, exclusion line left for the audit branch.
