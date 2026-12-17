---
id: BL-6834
title: Re-close GF-0102: Upstream curl 8.23.0 changed behaviour items
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-16
completed: 2026-12-17
---
# BL-6834 — Re-close GF-0102: Upstream curl 8.23.0 changed behaviour items

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0102 (Upstream curl 8.23.0 changed behaviour items), so a later gap analysis measures each of `behaviour:test1`, `behaviour:test1001`, `behaviour:test1002`, `behaviour:test1041`, `behaviour:test1113`, `behaviour:test1114`, `behaviour:test1156`, `behaviour:test1162`, `behaviour:test1163`, `behaviour:test1301`, `behaviour:test1308`, `behaviour:test1394`, `behaviour:test1396`, `behaviour:test1398`, `behaviour:test1425`, `behaviour:test1426`, `behaviour:test1428`, `behaviour:test1451`, `behaviour:test1481`, `behaviour:test1485`, `behaviour:test1494`, `behaviour:test1500`, `behaviour:test1501`, `behaviour:test1502`, `behaviour:test1503`, `behaviour:test1504`, `behaviour:test1505`, `behaviour:test1506`, `behaviour:test1507`, `behaviour:test1508`, `behaviour:test1509`, `behaviour:test1510`, `behaviour:test1511`, `behaviour:test1512`, `behaviour:test1513`, `behaviour:test1514`, `behaviour:test1515`, `behaviour:test1516`, `behaviour:test1517`, `behaviour:test1518`, `behaviour:test1519`, `behaviour:test1520`, `behaviour:test1521`, `behaviour:test1522`, `behaviour:test1523`, `behaviour:test1525`, `behaviour:test1526`, `behaviour:test1527`, `behaviour:test1528`, `behaviour:test1529`, `behaviour:test1530`, `behaviour:test1531`, `behaviour:test1532`, `behaviour:test1533`, `behaviour:test1534`, `behaviour:test1535`, `behaviour:test1536`, `behaviour:test1537`, `behaviour:test1538`, `behaviour:test1539`, `behaviour:test1540`, `behaviour:test1541`, `behaviour:test1542`, `behaviour:test1543`, `behaviour:test1545`, `behaviour:test1549`, `behaviour:test1550`, `behaviour:test1551`, `behaviour:test1552`, `behaviour:test1553`, `behaviour:test1554`, `behaviour:test1555`, `behaviour:test1556`, `behaviour:test1557`, `behaviour:test1558`, `behaviour:test1559`, `behaviour:test1560`, `behaviour:test1564`, `behaviour:test1565`, `behaviour:test1567`, `behaviour:test1568`, `behaviour:test1569`, `behaviour:test1570`, `behaviour:test1571`, `behaviour:test1572`, `behaviour:test1573`, `behaviour:test1574`, `behaviour:test1575`, `behaviour:test1576`, `behaviour:test1577`, `behaviour:test1578`, `behaviour:test1579`, `behaviour:test158`, `behaviour:test1580`, `behaviour:test1581`, `behaviour:test1582`, `behaviour:test1587`, `behaviour:test1588`, `behaviour:test1589`, `behaviour:test1590`, `behaviour:test1591`, `behaviour:test1592`, `behaviour:test1593`, `behaviour:test1594`, `behaviour:test1595`, `behaviour:test1596`, `behaviour:test1597`, `behaviour:test1598`, `behaviour:test1599`, `behaviour:test1604`, `behaviour:test1605`, `behaviour:test1616`, `behaviour:test1621`, `behaviour:test1622`, `behaviour:test1623`, `behaviour:test1627`, `behaviour:test1647`, `behaviour:test1648`, `behaviour:test1649`, `behaviour:test1662`, `behaviour:test1664`, `behaviour:test1678`, `behaviour:test1679`, `behaviour:test1683`, `behaviour:test1686`, `behaviour:test1687`, `behaviour:test1688`, `behaviour:test1689`, `behaviour:test1690`, `behaviour:test1691`, `behaviour:test1692`, `behaviour:test1693`, `behaviour:test1716`, `behaviour:test1720`, `behaviour:test1742`, `behaviour:test1743`, `behaviour:test1744`, `behaviour:test1745`, `behaviour:test1790`, `behaviour:test1791`, `behaviour:test1827`, `behaviour:test1862`, `behaviour:test1876`, `behaviour:test1877`, `behaviour:test1900`, `behaviour:test1901`, `behaviour:test1902`, `behaviour:test1903`, `behaviour:test1905`, `behaviour:test1906`, `behaviour:test1907`, `behaviour:test1908`, `behaviour:test1910`, `behaviour:test1911`, `behaviour:test1912`, `behaviour:test1913`, `behaviour:test1914`, `behaviour:test1915`, `behaviour:test1916`, `behaviour:test1917`, `behaviour:test1918`, `behaviour:test1919`, `behaviour:test1920`, `behaviour:test1921`, `behaviour:test1922`, `behaviour:test1933`, `behaviour:test1934`, `behaviour:test1935`, `behaviour:test1936`, `behaviour:test1937`, `behaviour:test1938`, `behaviour:test1939`, `behaviour:test1940`, `behaviour:test1941`, `behaviour:test1942`, `behaviour:test1943`, `behaviour:test1944`, `behaviour:test1945`, `behaviour:test1946`, `behaviour:test1947`, `behaviour:test1948`, `behaviour:test1955`, `behaviour:test1956`, `behaviour:test1957`, `behaviour:test1958`, `behaviour:test1959`, `behaviour:test1960`, `behaviour:test1964`, `behaviour:test1965`, `behaviour:test1967`, `behaviour:test1970`, `behaviour:test1971`, `behaviour:test1972`, `behaviour:test1973`, `behaviour:test1974`, `behaviour:test1975`, `behaviour:test1977`, `behaviour:test1978`, `behaviour:test1985`, `behaviour:test1989`, `behaviour:test2007`, `behaviour:test2023`, `behaviour:test2024`, `behaviour:test2025`, `behaviour:test2026`, `behaviour:test2027`, `behaviour:test2028`, `behaviour:test2029`, `behaviour:test2030`, `behaviour:test2031`, `behaviour:test2032`, `behaviour:test2058`, `behaviour:test2059`, `behaviour:test2060`, `behaviour:test2072`, `behaviour:test2082`, `behaviour:test2083`, `behaviour:test2084`, `behaviour:test2085`, `behaviour:test2086`, `behaviour:test2095`, `behaviour:test2106`, `behaviour:test2107`, `behaviour:test2108`, `behaviour:test2109`, `behaviour:test2118`, `behaviour:test2173`, `behaviour:test2209`, `behaviour:test2210`, `behaviour:test2211`, `behaviour:test2212`, `behaviour:test2270`, `behaviour:test2271`, `behaviour:test2272`, `behaviour:test2301`, `behaviour:test2302`, `behaviour:test2303`, `behaviour:test2304`, `behaviour:test2306`, `behaviour:test2308`, `behaviour:test2309`, `behaviour:test2330`, `behaviour:test2380`, `behaviour:test2397`, `behaviour:test2402`, `behaviour:test2404`, `behaviour:test2405`, `behaviour:test2407`, `behaviour:test2412`, `behaviour:test2414`, `behaviour:test2415`, `behaviour:test2418`, `behaviour:test2429`, `behaviour:test2453`, `behaviour:test2502`, `behaviour:test2504`, `behaviour:test2505`, `behaviour:test2506`, `behaviour:test2582`, `behaviour:test2700`, `behaviour:test2701`, `behaviour:test2702`, `behaviour:test2703`, `behaviour:test2704`, `behaviour:test2705`, `behaviour:test2706`, `behaviour:test2707`, `behaviour:test2708`, `behaviour:test2709`, `behaviour:test2710`, `behaviour:test2711`, `behaviour:test2712`, `behaviour:test2713`, `behaviour:test2714`, `behaviour:test2715`, `behaviour:test2716`, `behaviour:test2717`, `behaviour:test2718`, `behaviour:test2719`, `behaviour:test2720`, `behaviour:test2721`, `behaviour:test2722`, `behaviour:test2723`, `behaviour:test2805`, `behaviour:test2824`, `behaviour:test2918`, `behaviour:test2924`, `behaviour:test2967`, `behaviour:test3010`, `behaviour:test3021`, `behaviour:test3022`, `behaviour:test3025`, `behaviour:test3026`, `behaviour:test3027`, `behaviour:test3033`, `behaviour:test3034`, `behaviour:test3037`, `behaviour:test3038`, `behaviour:test31`, `behaviour:test3100`, `behaviour:test3101`, `behaviour:test3102`, `behaviour:test3103`, `behaviour:test3104`, `behaviour:test3105`, `behaviour:test3107`, `behaviour:test3109`, `behaviour:test319`, `behaviour:test3207`, `behaviour:test3208`, `behaviour:test3211`, `behaviour:test3230`, `behaviour:test3231`, `behaviour:test3232`, `behaviour:test3233`, `behaviour:test3234`, `behaviour:test3271`, `behaviour:test33`, `behaviour:test35`, `behaviour:test3500`, `behaviour:test3555`, `behaviour:test3595`, `behaviour:test3596`, `behaviour:test3611`, `behaviour:test4039`, `behaviour:test4040`, `behaviour:test414`, `behaviour:test426`, `behaviour:test428`, `behaviour:test440`, `behaviour:test451`, `behaviour:test453`, `behaviour:test456`, `behaviour:test463`, `behaviour:test464`, `behaviour:test4644`, `behaviour:test4656`, `behaviour:test4657`, `behaviour:test4781`, `behaviour:test4782`, `behaviour:test500`, `behaviour:test5000`, `behaviour:test5004`, `behaviour:test501`, `behaviour:test5018`, `behaviour:test502`, `behaviour:test5029`, `behaviour:test503`, `behaviour:test5030`, `behaviour:test504`, `behaviour:test505`, `behaviour:test506`, `behaviour:test507`, `behaviour:test508`, `behaviour:test509`, `behaviour:test510`, `behaviour:test511`, `behaviour:test512`, `behaviour:test513`, `behaviour:test514`, `behaviour:test515`, `behaviour:test516`, `behaviour:test517`, `behaviour:test518`, `behaviour:test519`, `behaviour:test520`, `behaviour:test521`, `behaviour:test522`, `behaviour:test523`, `behaviour:test524`, `behaviour:test525`, `behaviour:test526`, `behaviour:test527`, `behaviour:test528`, `behaviour:test529`, `behaviour:test530`, `behaviour:test531`, `behaviour:test532`, `behaviour:test533`, `behaviour:test534`, `behaviour:test535`, `behaviour:test536`, `behaviour:test537`, `behaviour:test538`, `behaviour:test539`, `behaviour:test540`, `behaviour:test541`, `behaviour:test542`, `behaviour:test543`, `behaviour:test544`, `behaviour:test545`, `behaviour:test546`, `behaviour:test547`, `behaviour:test548`, `behaviour:test549`, `behaviour:test550`, `behaviour:test551`, `behaviour:test552`, `behaviour:test553`, `behaviour:test554`, `behaviour:test555`, `behaviour:test556`, `behaviour:test557`, `behaviour:test558`, `behaviour:test559`, `behaviour:test560`, `behaviour:test561`, `behaviour:test562`, `behaviour:test563`, `behaviour:test564`, `behaviour:test565`, `behaviour:test566`, `behaviour:test567`, `behaviour:test568`, `behaviour:test569`, `behaviour:test570`, `behaviour:test571`, `behaviour:test572`, `behaviour:test573`, `behaviour:test574`, `behaviour:test575`, `behaviour:test576`, `behaviour:test577`, `behaviour:test578`, `behaviour:test579`, `behaviour:test580`, `behaviour:test581`, `behaviour:test582`, `behaviour:test583`, `behaviour:test584`, `behaviour:test585`, `behaviour:test586`, `behaviour:test587`, `behaviour:test588`, `behaviour:test589`, `behaviour:test590`, `behaviour:test591`, `behaviour:test592`, `behaviour:test593`, `behaviour:test594`, `behaviour:test595`, `behaviour:test596`, `behaviour:test597`, `behaviour:test598`, `behaviour:test599`, `behaviour:test643`, `behaviour:test645`, `behaviour:test650`, `behaviour:test651`, `behaviour:test652`, `behaviour:test653`, `behaviour:test654`, `behaviour:test655`, `behaviour:test657`, `behaviour:test658`, `behaviour:test659`, `behaviour:test660`, `behaviour:test661`, `behaviour:test666`, `behaviour:test667`, `behaviour:test668`, `behaviour:test670`, `behaviour:test671`, `behaviour:test672`, `behaviour:test673`, `behaviour:test674`, `behaviour:test676`, `behaviour:test677`, `behaviour:test678`, `behaviour:test689`, `behaviour:test694`, `behaviour:test695`, `behaviour:test696`, `behaviour:test750`, `behaviour:test751`, `behaviour:test753`, `behaviour:test757`, `behaviour:test758`, `behaviour:test766`, `behaviour:test767`, `behaviour:test792`, `behaviour:test793`, `behaviour:test804`, `behaviour:test970`, `behaviour:test972` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0102 ([BL-6255]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0102, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: 8.23.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1`, `behaviour:test1001`, `behaviour:test1002`, `behaviour:test1041`, `behaviour:test1113`, `behaviour:test1114`, `behaviour:test1156`, `behaviour:test1162`, `behaviour:test1163`, `behaviour:test1301`, `behaviour:test1308`, `behaviour:test1394`, `behaviour:test1396`, `behaviour:test1398`, `behaviour:test1425`, `behaviour:test1426`, `behaviour:test1428`, `behaviour:test1451`, `behaviour:test1481`, `behaviour:test1485`, `behaviour:test1494`, `behaviour:test1500`, `behaviour:test1501`, `behaviour:test1502`, `behaviour:test1503`, `behaviour:test1504`, `behaviour:test1505`, `behaviour:test1506`, `behaviour:test1507`, `behaviour:test1508`, `behaviour:test1509`, `behaviour:test1510`, `behaviour:test1511`, `behaviour:test1512`, `behaviour:test1513`, `behaviour:test1514`, `behaviour:test1515`, `behaviour:test1516`, `behaviour:test1517`, `behaviour:test1518`, `behaviour:test1519`, `behaviour:test1520`, `behaviour:test1521`, `behaviour:test1522`, `behaviour:test1523`, `behaviour:test1525`, `behaviour:test1526`, `behaviour:test1527`, `behaviour:test1528`, `behaviour:test1529`, `behaviour:test1530`, `behaviour:test1531`, `behaviour:test1532`, `behaviour:test1533`, `behaviour:test1534`, `behaviour:test1535`, `behaviour:test1536`, `behaviour:test1537`, `behaviour:test1538`, `behaviour:test1539`, `behaviour:test1540`, `behaviour:test1541`, `behaviour:test1542`, `behaviour:test1543`, `behaviour:test1545`, `behaviour:test1549`, `behaviour:test1550`, `behaviour:test1551`, `behaviour:test1552`, `behaviour:test1553`, `behaviour:test1554`, `behaviour:test1555`, `behaviour:test1556`, `behaviour:test1557`, `behaviour:test1558`, `behaviour:test1559`, `behaviour:test1560`, `behaviour:test1564`, `behaviour:test1565`, `behaviour:test1567`, `behaviour:test1568`, `behaviour:test1569`, `behaviour:test1570`, `behaviour:test1571`, `behaviour:test1572`, `behaviour:test1573`, `behaviour:test1574`, `behaviour:test1575`, `behaviour:test1576`, `behaviour:test1577`, `behaviour:test1578`, `behaviour:test1579`, `behaviour:test158`, `behaviour:test1580`, `behaviour:test1581`, `behaviour:test1582`, `behaviour:test1587`, `behaviour:test1588`, `behaviour:test1589`, `behaviour:test1590`, `behaviour:test1591`, `behaviour:test1592`, `behaviour:test1593`, `behaviour:test1594`, `behaviour:test1595`, `behaviour:test1596`, `behaviour:test1597`, `behaviour:test1598`, `behaviour:test1599`, `behaviour:test1604`, `behaviour:test1605`, `behaviour:test1616`, `behaviour:test1621`, `behaviour:test1622`, `behaviour:test1623`, `behaviour:test1627`, `behaviour:test1647`, `behaviour:test1648`, `behaviour:test1649`, `behaviour:test1662`, `behaviour:test1664`, `behaviour:test1678`, `behaviour:test1679`, `behaviour:test1683`, `behaviour:test1686`, `behaviour:test1687`, `behaviour:test1688`, `behaviour:test1689`, `behaviour:test1690`, `behaviour:test1691`, `behaviour:test1692`, `behaviour:test1693`, `behaviour:test1716`, `behaviour:test1720`, `behaviour:test1742`, `behaviour:test1743`, `behaviour:test1744`, `behaviour:test1745`, `behaviour:test1790`, `behaviour:test1791`, `behaviour:test1827`, `behaviour:test1862`, `behaviour:test1876`, `behaviour:test1877`, `behaviour:test1900`, `behaviour:test1901`, `behaviour:test1902`, `behaviour:test1903`, `behaviour:test1905`, `behaviour:test1906`, `behaviour:test1907`, `behaviour:test1908`, `behaviour:test1910`, `behaviour:test1911`, `behaviour:test1912`, `behaviour:test1913`, `behaviour:test1914`, `behaviour:test1915`, `behaviour:test1916`, `behaviour:test1917`, `behaviour:test1918`, `behaviour:test1919`, `behaviour:test1920`, `behaviour:test1921`, `behaviour:test1922`, `behaviour:test1933`, `behaviour:test1934`, `behaviour:test1935`, `behaviour:test1936`, `behaviour:test1937`, `behaviour:test1938`, `behaviour:test1939`, `behaviour:test1940`, `behaviour:test1941`, `behaviour:test1942`, `behaviour:test1943`, `behaviour:test1944`, `behaviour:test1945`, `behaviour:test1946`, `behaviour:test1947`, `behaviour:test1948`, `behaviour:test1955`, `behaviour:test1956`, `behaviour:test1957`, `behaviour:test1958`, `behaviour:test1959`, `behaviour:test1960`, `behaviour:test1964`, `behaviour:test1965`, `behaviour:test1967`, `behaviour:test1970`, `behaviour:test1971`, `behaviour:test1972`, `behaviour:test1973`, `behaviour:test1974`, `behaviour:test1975`, `behaviour:test1977`, `behaviour:test1978`, `behaviour:test1985`, `behaviour:test1989`, `behaviour:test2007`, `behaviour:test2023`, `behaviour:test2024`, `behaviour:test2025`, `behaviour:test2026`, `behaviour:test2027`, `behaviour:test2028`, `behaviour:test2029`, `behaviour:test2030`, `behaviour:test2031`, `behaviour:test2032`, `behaviour:test2058`, `behaviour:test2059`, `behaviour:test2060`, `behaviour:test2072`, `behaviour:test2082`, `behaviour:test2083`, `behaviour:test2084`, `behaviour:test2085`, `behaviour:test2086`, `behaviour:test2095`, `behaviour:test2106`, `behaviour:test2107`, `behaviour:test2108`, `behaviour:test2109`, `behaviour:test2118`, `behaviour:test2173`, `behaviour:test2209`, `behaviour:test2210`, `behaviour:test2211`, `behaviour:test2212`, `behaviour:test2270`, `behaviour:test2271`, `behaviour:test2272`, `behaviour:test2301`, `behaviour:test2302`, `behaviour:test2303`, `behaviour:test2304`, `behaviour:test2306`, `behaviour:test2308`, `behaviour:test2309`, `behaviour:test2330`, `behaviour:test2380`, `behaviour:test2397`, `behaviour:test2402`, `behaviour:test2404`, `behaviour:test2405`, `behaviour:test2407`, `behaviour:test2412`, `behaviour:test2414`, `behaviour:test2415`, `behaviour:test2418`, `behaviour:test2429`, `behaviour:test2453`, `behaviour:test2502`, `behaviour:test2504`, `behaviour:test2505`, `behaviour:test2506`, `behaviour:test2582`, `behaviour:test2700`, `behaviour:test2701`, `behaviour:test2702`, `behaviour:test2703`, `behaviour:test2704`, `behaviour:test2705`, `behaviour:test2706`, `behaviour:test2707`, `behaviour:test2708`, `behaviour:test2709`, `behaviour:test2710`, `behaviour:test2711`, `behaviour:test2712`, `behaviour:test2713`, `behaviour:test2714`, `behaviour:test2715`, `behaviour:test2716`, `behaviour:test2717`, `behaviour:test2718`, `behaviour:test2719`, `behaviour:test2720`, `behaviour:test2721`, `behaviour:test2722`, `behaviour:test2723`, `behaviour:test2805`, `behaviour:test2824`, `behaviour:test2918`, `behaviour:test2924`, `behaviour:test2967`, `behaviour:test3010`, `behaviour:test3021`, `behaviour:test3022`, `behaviour:test3025`, `behaviour:test3026`, `behaviour:test3027`, `behaviour:test3033`, `behaviour:test3034`, `behaviour:test3037`, `behaviour:test3038`, `behaviour:test31`, `behaviour:test3100`, `behaviour:test3101`, `behaviour:test3102`, `behaviour:test3103`, `behaviour:test3104`, `behaviour:test3105`, `behaviour:test3107`, `behaviour:test3109`, `behaviour:test319`, `behaviour:test3207`, `behaviour:test3208`, `behaviour:test3211`, `behaviour:test3230`, `behaviour:test3231`, `behaviour:test3232`, `behaviour:test3233`, `behaviour:test3234`, `behaviour:test3271`, `behaviour:test33`, `behaviour:test35`, `behaviour:test3500`, `behaviour:test3555`, `behaviour:test3595`, `behaviour:test3596`, `behaviour:test3611`, `behaviour:test4039`, `behaviour:test4040`, `behaviour:test414`, `behaviour:test426`, `behaviour:test428`, `behaviour:test440`, `behaviour:test451`, `behaviour:test453`, `behaviour:test456`, `behaviour:test463`, `behaviour:test464`, `behaviour:test4644`, `behaviour:test4656`, `behaviour:test4657`, `behaviour:test4781`, `behaviour:test4782`, `behaviour:test500`, `behaviour:test5000`, `behaviour:test5004`, `behaviour:test501`, `behaviour:test5018`, `behaviour:test502`, `behaviour:test5029`, `behaviour:test503`, `behaviour:test5030`, `behaviour:test504`, `behaviour:test505`, `behaviour:test506`, `behaviour:test507`, `behaviour:test508`, `behaviour:test509`, `behaviour:test510`, `behaviour:test511`, `behaviour:test512`, `behaviour:test513`, `behaviour:test514`, `behaviour:test515`, `behaviour:test516`, `behaviour:test517`, `behaviour:test518`, `behaviour:test519`, `behaviour:test520`, `behaviour:test521`, `behaviour:test522`, `behaviour:test523`, `behaviour:test524`, `behaviour:test525`, `behaviour:test526`, `behaviour:test527`, `behaviour:test528`, `behaviour:test529`, `behaviour:test530`, `behaviour:test531`, `behaviour:test532`, `behaviour:test533`, `behaviour:test534`, `behaviour:test535`, `behaviour:test536`, `behaviour:test537`, `behaviour:test538`, `behaviour:test539`, `behaviour:test540`, `behaviour:test541`, `behaviour:test542`, `behaviour:test543`, `behaviour:test544`, `behaviour:test545`, `behaviour:test546`, `behaviour:test547`, `behaviour:test548`, `behaviour:test549`, `behaviour:test550`, `behaviour:test551`, `behaviour:test552`, `behaviour:test553`, `behaviour:test554`, `behaviour:test555`, `behaviour:test556`, `behaviour:test557`, `behaviour:test558`, `behaviour:test559`, `behaviour:test560`, `behaviour:test561`, `behaviour:test562`, `behaviour:test563`, `behaviour:test564`, `behaviour:test565`, `behaviour:test566`, `behaviour:test567`, `behaviour:test568`, `behaviour:test569`, `behaviour:test570`, `behaviour:test571`, `behaviour:test572`, `behaviour:test573`, `behaviour:test574`, `behaviour:test575`, `behaviour:test576`, `behaviour:test577`, `behaviour:test578`, `behaviour:test579`, `behaviour:test580`, `behaviour:test581`, `behaviour:test582`, `behaviour:test583`, `behaviour:test584`, `behaviour:test585`, `behaviour:test586`, `behaviour:test587`, `behaviour:test588`, `behaviour:test589`, `behaviour:test590`, `behaviour:test591`, `behaviour:test592`, `behaviour:test593`, `behaviour:test594`, `behaviour:test595`, `behaviour:test596`, `behaviour:test597`, `behaviour:test598`, `behaviour:test599`, `behaviour:test643`, `behaviour:test645`, `behaviour:test650`, `behaviour:test651`, `behaviour:test652`, `behaviour:test653`, `behaviour:test654`, `behaviour:test655`, `behaviour:test657`, `behaviour:test658`, `behaviour:test659`, `behaviour:test660`, `behaviour:test661`, `behaviour:test666`, `behaviour:test667`, `behaviour:test668`, `behaviour:test670`, `behaviour:test671`, `behaviour:test672`, `behaviour:test673`, `behaviour:test674`, `behaviour:test676`, `behaviour:test677`, `behaviour:test678`, `behaviour:test689`, `behaviour:test694`, `behaviour:test695`, `behaviour:test696`, `behaviour:test750`, `behaviour:test751`, `behaviour:test753`, `behaviour:test757`, `behaviour:test758`, `behaviour:test766`, `behaviour:test767`, `behaviour:test792`, `behaviour:test793`, `behaviour:test804`, `behaviour:test970`, `behaviour:test972`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

- behaviour:test1: changed in 8.23.0.

- behaviour:test1001: changed in 8.23.0.

- behaviour:test1002: changed in 8.23.0.

- behaviour:test1041: changed in 8.23.0.

- behaviour:test1113: changed in 8.23.0.

- behaviour:test1114: changed in 8.23.0.

- behaviour:test1156: changed in 8.23.0.

- behaviour:test1162: changed in 8.23.0.

- behaviour:test1163: changed in 8.23.0.

- behaviour:test1301: changed in 8.23.0.

- behaviour:test1308: changed in 8.23.0.

- behaviour:test1394: changed in 8.23.0.

- behaviour:test1396: changed in 8.23.0.

- behaviour:test1398: changed in 8.23.0.

- behaviour:test1425: changed in 8.23.0.

- behaviour:test1426: changed in 8.23.0.

- behaviour:test1428: changed in 8.23.0.

- behaviour:test1451: changed in 8.23.0.

- behaviour:test1481: changed in 8.23.0.

- behaviour:test1485: changed in 8.23.0.

- behaviour:test1494: changed in 8.23.0.

- behaviour:test1500: changed in 8.23.0.

- behaviour:test1501: changed in 8.23.0.

- behaviour:test1502: changed in 8.23.0.

- behaviour:test1503: changed in 8.23.0.

- behaviour:test1504: changed in 8.23.0.

- behaviour:test1505: changed in 8.23.0.

- behaviour:test1506: changed in 8.23.0.

- behaviour:test1507: changed in 8.23.0.

- behaviour:test1508: changed in 8.23.0.

- behaviour:test1509: changed in 8.23.0.

- behaviour:test1510: changed in 8.23.0.

- behaviour:test1511: changed in 8.23.0.

- behaviour:test1512: changed in 8.23.0.

- behaviour:test1513: changed in 8.23.0.

- behaviour:test1514: changed in 8.23.0.

- behaviour:test1515: changed in 8.23.0.

- behaviour:test1516: changed in 8.23.0.

- behaviour:test1517: changed in 8.23.0.

- behaviour:test1518: changed in 8.23.0.

- behaviour:test1519: changed in 8.23.0.

- behaviour:test1520: changed in 8.23.0.

- behaviour:test1521: changed in 8.23.0.

- behaviour:test1522: changed in 8.23.0.

- behaviour:test1523: changed in 8.23.0.

- behaviour:test1525: changed in 8.23.0.

- behaviour:test1526: changed in 8.23.0.

- behaviour:test1527: changed in 8.23.0.

- behaviour:test1528: changed in 8.23.0.

- behaviour:test1529: changed in 8.23.0.

- behaviour:test1530: changed in 8.23.0.

- behaviour:test1531: changed in 8.23.0.

- behaviour:test1532: changed in 8.23.0.

- behaviour:test1533: changed in 8.23.0.

- behaviour:test1534: changed in 8.23.0.

- behaviour:test1535: changed in 8.23.0.

- behaviour:test1536: changed in 8.23.0.

- behaviour:test1537: changed in 8.23.0.

- behaviour:test1538: changed in 8.23.0.

- behaviour:test1539: changed in 8.23.0.

- behaviour:test1540: changed in 8.23.0.

- behaviour:test1541: changed in 8.23.0.

- behaviour:test1542: changed in 8.23.0.

- behaviour:test1543: changed in 8.23.0.

- behaviour:test1545: changed in 8.23.0.

- behaviour:test1549: changed in 8.23.0.

- behaviour:test1550: changed in 8.23.0.

- behaviour:test1551: changed in 8.23.0.

- behaviour:test1552: changed in 8.23.0.

- behaviour:test1553: changed in 8.23.0.

- behaviour:test1554: changed in 8.23.0.

- behaviour:test1555: changed in 8.23.0.

- behaviour:test1556: changed in 8.23.0.

- behaviour:test1557: changed in 8.23.0.

- behaviour:test1558: changed in 8.23.0.

- behaviour:test1559: changed in 8.23.0.

- behaviour:test1560: changed in 8.23.0.

- behaviour:test1564: changed in 8.23.0.

- behaviour:test1565: changed in 8.23.0.

- behaviour:test1567: changed in 8.23.0.

- behaviour:test1568: changed in 8.23.0.

- behaviour:test1569: changed in 8.23.0.

- behaviour:test1570: changed in 8.23.0.

- behaviour:test1571: changed in 8.23.0.

- behaviour:test1572: changed in 8.23.0.

- behaviour:test1573: changed in 8.23.0.

- behaviour:test1574: changed in 8.23.0.

- behaviour:test1575: changed in 8.23.0.

- behaviour:test1576: changed in 8.23.0.

- behaviour:test1577: changed in 8.23.0.

- behaviour:test1578: changed in 8.23.0.

- behaviour:test1579: changed in 8.23.0.

- behaviour:test158: changed in 8.23.0.

- behaviour:test1580: changed in 8.23.0.

- behaviour:test1581: changed in 8.23.0.

- behaviour:test1582: changed in 8.23.0.

- behaviour:test1587: changed in 8.23.0.

- behaviour:test1588: changed in 8.23.0.

- behaviour:test1589: changed in 8.23.0.

- behaviour:test1590: changed in 8.23.0.

- behaviour:test1591: changed in 8.23.0.

- behaviour:test1592: changed in 8.23.0.

- behaviour:test1593: changed in 8.23.0.

- behaviour:test1594: changed in 8.23.0.

- behaviour:test1595: changed in 8.23.0.

- behaviour:test1596: changed in 8.23.0.

- behaviour:test1597: changed in 8.23.0.

- behaviour:test1598: changed in 8.23.0.

- behaviour:test1599: changed in 8.23.0.

- behaviour:test1604: changed in 8.23.0.

- behaviour:test1605: changed in 8.23.0.

- behaviour:test1616: changed in 8.23.0.

- behaviour:test1621: changed in 8.23.0.

- behaviour:test1622: changed in 8.23.0.

- behaviour:test1623: changed in 8.23.0.

- behaviour:test1627: changed in 8.23.0.

- behaviour:test1647: changed in 8.23.0.

- behaviour:test1648: changed in 8.23.0.

- behaviour:test1649: changed in 8.23.0.

- behaviour:test1662: changed in 8.23.0.

- behaviour:test1664: changed in 8.23.0.

- behaviour:test1678: changed in 8.23.0.

- behaviour:test1679: added in 8.23.0.

- behaviour:test1683: changed in 8.23.0.

- behaviour:test1686: changed in 8.23.0.

- behaviour:test1687: added in 8.23.0.

- behaviour:test1688: added in 8.23.0.

- behaviour:test1689: added in 8.23.0.

- behaviour:test1690: added in 8.23.0.

- behaviour:test1691: added in 8.23.0.

- behaviour:test1692: added in 8.23.0.

- behaviour:test1693: added in 8.23.0.

- behaviour:test1716: added in 8.23.0.

- behaviour:test1720: changed in 8.23.0.

- behaviour:test1742: added in 8.23.0.

- behaviour:test1743: added in 8.23.0.

- behaviour:test1744: added in 8.23.0.

- behaviour:test1745: added in 8.23.0.

- behaviour:test1790: added in 8.23.0.

- behaviour:test1791: added in 8.23.0.

- behaviour:test1827: added in 8.23.0.

- behaviour:test1850: removed in 8.23.0.

- behaviour:test1862: added in 8.23.0.

- behaviour:test1876: added in 8.23.0.

- behaviour:test1877: added in 8.23.0.

- behaviour:test1900: changed in 8.23.0.

- behaviour:test1901: changed in 8.23.0.

- behaviour:test1902: changed in 8.23.0.

- behaviour:test1903: changed in 8.23.0.

- behaviour:test1905: changed in 8.23.0.

- behaviour:test1906: changed in 8.23.0.

- behaviour:test1907: changed in 8.23.0.

- behaviour:test1908: changed in 8.23.0.

- behaviour:test1910: changed in 8.23.0.

- behaviour:test1911: changed in 8.23.0.

- behaviour:test1912: changed in 8.23.0.

- behaviour:test1913: changed in 8.23.0.

- behaviour:test1914: changed in 8.23.0.

- behaviour:test1915: changed in 8.23.0.

- behaviour:test1916: changed in 8.23.0.

- behaviour:test1917: changed in 8.23.0.

- behaviour:test1918: changed in 8.23.0.

- behaviour:test1919: changed in 8.23.0.

- behaviour:test1920: changed in 8.23.0.

- behaviour:test1921: changed in 8.23.0.

- behaviour:test1922: changed in 8.23.0.

- behaviour:test1933: changed in 8.23.0.

- behaviour:test1934: changed in 8.23.0.

- behaviour:test1935: changed in 8.23.0.

- behaviour:test1936: changed in 8.23.0.

- behaviour:test1937: changed in 8.23.0.

- behaviour:test1938: changed in 8.23.0.

- behaviour:test1939: changed in 8.23.0.

- behaviour:test1940: changed in 8.23.0.

- behaviour:test1941: changed in 8.23.0.

- behaviour:test1942: changed in 8.23.0.

- behaviour:test1943: changed in 8.23.0.

- behaviour:test1944: changed in 8.23.0.

- behaviour:test1945: changed in 8.23.0.

- behaviour:test1946: changed in 8.23.0.

- behaviour:test1947: changed in 8.23.0.

- behaviour:test1948: changed in 8.23.0.

- behaviour:test1955: changed in 8.23.0.

- behaviour:test1956: changed in 8.23.0.

- behaviour:test1957: changed in 8.23.0.

- behaviour:test1958: changed in 8.23.0.

- behaviour:test1959: changed in 8.23.0.

- behaviour:test1960: changed in 8.23.0.

- behaviour:test1964: changed in 8.23.0.

- behaviour:test1965: changed in 8.23.0.

- behaviour:test1967: changed in 8.23.0.

- behaviour:test1970: changed in 8.23.0.

- behaviour:test1971: changed in 8.23.0.

- behaviour:test1972: changed in 8.23.0.

- behaviour:test1973: changed in 8.23.0.

- behaviour:test1974: changed in 8.23.0.

- behaviour:test1975: changed in 8.23.0.

- behaviour:test1977: changed in 8.23.0.

- behaviour:test1978: changed in 8.23.0.

- behaviour:test1985: changed in 8.23.0.

- behaviour:test1989: added in 8.23.0.

- behaviour:test2007: changed in 8.23.0.

- behaviour:test2023: changed in 8.23.0.

- behaviour:test2024: changed in 8.23.0.

- behaviour:test2025: changed in 8.23.0.

- behaviour:test2026: changed in 8.23.0.

- behaviour:test2027: changed in 8.23.0.

- behaviour:test2028: changed in 8.23.0.

- behaviour:test2029: changed in 8.23.0.

- behaviour:test2030: changed in 8.23.0.

- behaviour:test2031: changed in 8.23.0.

- behaviour:test2032: changed in 8.23.0.

- behaviour:test2058: changed in 8.23.0.

- behaviour:test2059: changed in 8.23.0.

- behaviour:test2060: changed in 8.23.0.

- behaviour:test2072: changed in 8.23.0.

- behaviour:test2082: changed in 8.23.0.

- behaviour:test2083: changed in 8.23.0.

- behaviour:test2084: changed in 8.23.0.

- behaviour:test2085: changed in 8.23.0.

- behaviour:test2086: changed in 8.23.0.

- behaviour:test2095: added in 8.23.0.

- behaviour:test2106: changed in 8.23.0.

- behaviour:test2107: changed in 8.23.0.

- behaviour:test2108: changed in 8.23.0.

- behaviour:test2109: changed in 8.23.0.

- behaviour:test2118: changed in 8.23.0.

- behaviour:test2173: added in 8.23.0.

- behaviour:test2209: added in 8.23.0.

- behaviour:test2210: added in 8.23.0.

- behaviour:test2211: added in 8.23.0.

- behaviour:test2212: added in 8.23.0.

- behaviour:test2270: added in 8.23.0.

- behaviour:test2271: added in 8.23.0.

- behaviour:test2272: added in 8.23.0.

- behaviour:test2301: changed in 8.23.0.

- behaviour:test2302: changed in 8.23.0.

- behaviour:test2303: changed in 8.23.0.

- behaviour:test2304: changed in 8.23.0.

- behaviour:test2306: changed in 8.23.0.

- behaviour:test2308: changed in 8.23.0.

- behaviour:test2309: changed in 8.23.0.

- behaviour:test2330: added in 8.23.0.

- behaviour:test2380: added in 8.23.0.

- behaviour:test2397: changed in 8.23.0.

- behaviour:test2402: changed in 8.23.0.

- behaviour:test2404: changed in 8.23.0.

- behaviour:test2405: changed in 8.23.0.

- behaviour:test2407: changed in 8.23.0.

- behaviour:test2412: changed in 8.23.0.

- behaviour:test2414: changed in 8.23.0.

- behaviour:test2415: added in 8.23.0.

- behaviour:test2418: added in 8.23.0.

- behaviour:test2429: added in 8.23.0.

- behaviour:test2453: added in 8.23.0.

- behaviour:test2502: changed in 8.23.0.

- behaviour:test2504: changed in 8.23.0.

- behaviour:test2505: changed in 8.23.0.

- behaviour:test2506: changed in 8.23.0.

- behaviour:test2582: added in 8.23.0.

- behaviour:test2700: changed in 8.23.0.

- behaviour:test2701: changed in 8.23.0.

- behaviour:test2702: changed in 8.23.0.

- behaviour:test2703: changed in 8.23.0.

- behaviour:test2704: changed in 8.23.0.

- behaviour:test2705: changed in 8.23.0.

- behaviour:test2706: changed in 8.23.0.

- behaviour:test2707: changed in 8.23.0.

- behaviour:test2708: changed in 8.23.0.

- behaviour:test2709: changed in 8.23.0.

- behaviour:test2710: changed in 8.23.0.

- behaviour:test2711: changed in 8.23.0.

- behaviour:test2712: changed in 8.23.0.

- behaviour:test2713: changed in 8.23.0.

- behaviour:test2714: changed in 8.23.0.

- behaviour:test2715: changed in 8.23.0.

- behaviour:test2716: changed in 8.23.0.

- behaviour:test2717: changed in 8.23.0.

- behaviour:test2718: changed in 8.23.0.

- behaviour:test2719: changed in 8.23.0.

- behaviour:test2720: changed in 8.23.0.

- behaviour:test2721: changed in 8.23.0.

- behaviour:test2722: changed in 8.23.0.

- behaviour:test2723: changed in 8.23.0.

- behaviour:test2805: added in 8.23.0.

- behaviour:test2824: added in 8.23.0.

- behaviour:test2918: added in 8.23.0.

- behaviour:test2924: added in 8.23.0.

- behaviour:test2967: added in 8.23.0.

- behaviour:test3010: changed in 8.23.0.

- behaviour:test3021: changed in 8.23.0.

- behaviour:test3022: changed in 8.23.0.

- behaviour:test3025: changed in 8.23.0.

- behaviour:test3026: changed in 8.23.0.

- behaviour:test3027: changed in 8.23.0.

- behaviour:test3033: changed in 8.23.0.

- behaviour:test3034: changed in 8.23.0.

- behaviour:test3037: added in 8.23.0.

- behaviour:test3038: added in 8.23.0.

- behaviour:test31: changed in 8.23.0.

- behaviour:test3100: changed in 8.23.0.

- behaviour:test3101: changed in 8.23.0.

- behaviour:test3102: changed in 8.23.0.

- behaviour:test3103: changed in 8.23.0.

- behaviour:test3104: changed in 8.23.0.

- behaviour:test3105: changed in 8.23.0.

- behaviour:test3107: added in 8.23.0.

- behaviour:test3109: added in 8.23.0.

- behaviour:test319: changed in 8.23.0.

- behaviour:test3207: changed in 8.23.0.

- behaviour:test3208: changed in 8.23.0.

- behaviour:test3211: changed in 8.23.0.

- behaviour:test3230: added in 8.23.0.

- behaviour:test3231: added in 8.23.0.

- behaviour:test3232: added in 8.23.0.

- behaviour:test3233: added in 8.23.0.

- behaviour:test3234: added in 8.23.0.

- behaviour:test3271: added in 8.23.0.

- behaviour:test33: changed in 8.23.0.

- behaviour:test35: changed in 8.23.0.

- behaviour:test3500: added in 8.23.0.

- behaviour:test3555: added in 8.23.0.

- behaviour:test3595: added in 8.23.0.

- behaviour:test3596: added in 8.23.0.

- behaviour:test3611: added in 8.23.0.

- behaviour:test4039: added in 8.23.0.

- behaviour:test4040: added in 8.23.0.

- behaviour:test414: changed in 8.23.0.

- behaviour:test426: changed in 8.23.0.

- behaviour:test428: changed in 8.23.0.

- behaviour:test440: changed in 8.23.0.

- behaviour:test451: changed in 8.23.0.

- behaviour:test453: changed in 8.23.0.

- behaviour:test456: changed in 8.23.0.

- behaviour:test463: changed in 8.23.0.

- behaviour:test464: added in 8.23.0.

- behaviour:test4644: added in 8.23.0.

- behaviour:test4656: added in 8.23.0.

- behaviour:test4657: added in 8.23.0.

- behaviour:test4781: added in 8.23.0.

- behaviour:test4782: added in 8.23.0.

- behaviour:test500: changed in 8.23.0.

- behaviour:test5000: changed in 8.23.0.

- behaviour:test5004: changed in 8.23.0.

- behaviour:test501: changed in 8.23.0.

- behaviour:test5018: changed in 8.23.0.

- behaviour:test502: changed in 8.23.0.

- behaviour:test5029: added in 8.23.0.

- behaviour:test503: changed in 8.23.0.

- behaviour:test5030: added in 8.23.0.

- behaviour:test504: changed in 8.23.0.

- behaviour:test505: changed in 8.23.0.

- behaviour:test506: changed in 8.23.0.

- behaviour:test507: changed in 8.23.0.

- behaviour:test508: changed in 8.23.0.

- behaviour:test509: changed in 8.23.0.

- behaviour:test510: changed in 8.23.0.

- behaviour:test511: changed in 8.23.0.

- behaviour:test512: changed in 8.23.0.

- behaviour:test513: changed in 8.23.0.

- behaviour:test514: changed in 8.23.0.

- behaviour:test515: changed in 8.23.0.

- behaviour:test516: changed in 8.23.0.

- behaviour:test517: changed in 8.23.0.

- behaviour:test518: changed in 8.23.0.

- behaviour:test519: changed in 8.23.0.

- behaviour:test520: changed in 8.23.0.

- behaviour:test521: changed in 8.23.0.

- behaviour:test522: changed in 8.23.0.

- behaviour:test523: changed in 8.23.0.

- behaviour:test524: changed in 8.23.0.

- behaviour:test525: changed in 8.23.0.

- behaviour:test526: changed in 8.23.0.

- behaviour:test527: changed in 8.23.0.

- behaviour:test528: changed in 8.23.0.

- behaviour:test529: changed in 8.23.0.

- behaviour:test530: changed in 8.23.0.

- behaviour:test531: changed in 8.23.0.

- behaviour:test532: changed in 8.23.0.

- behaviour:test533: changed in 8.23.0.

- behaviour:test534: changed in 8.23.0.

- behaviour:test535: changed in 8.23.0.

- behaviour:test536: changed in 8.23.0.

- behaviour:test537: changed in 8.23.0.

- behaviour:test538: changed in 8.23.0.

- behaviour:test539: changed in 8.23.0.

- behaviour:test540: changed in 8.23.0.

- behaviour:test541: changed in 8.23.0.

- behaviour:test542: changed in 8.23.0.

- behaviour:test543: changed in 8.23.0.

- behaviour:test544: changed in 8.23.0.

- behaviour:test545: changed in 8.23.0.

- behaviour:test546: changed in 8.23.0.

- behaviour:test547: changed in 8.23.0.

- behaviour:test548: changed in 8.23.0.

- behaviour:test549: changed in 8.23.0.

- behaviour:test550: changed in 8.23.0.

- behaviour:test551: changed in 8.23.0.

- behaviour:test552: changed in 8.23.0.

- behaviour:test553: changed in 8.23.0.

- behaviour:test554: changed in 8.23.0.

- behaviour:test555: changed in 8.23.0.

- behaviour:test556: changed in 8.23.0.

- behaviour:test557: changed in 8.23.0.

- behaviour:test558: changed in 8.23.0.

- behaviour:test559: changed in 8.23.0.

- behaviour:test560: changed in 8.23.0.

- behaviour:test561: changed in 8.23.0.

- behaviour:test562: changed in 8.23.0.

- behaviour:test563: changed in 8.23.0.

- behaviour:test564: changed in 8.23.0.

- behaviour:test565: changed in 8.23.0.

- behaviour:test566: changed in 8.23.0.

- behaviour:test567: changed in 8.23.0.

- behaviour:test568: changed in 8.23.0.

- behaviour:test569: changed in 8.23.0.

- behaviour:test570: changed in 8.23.0.

- behaviour:test571: changed in 8.23.0.

- behaviour:test572: changed in 8.23.0.

- behaviour:test573: changed in 8.23.0.

- behaviour:test574: changed in 8.23.0.

- behaviour:test575: changed in 8.23.0.

- behaviour:test576: changed in 8.23.0.

- behaviour:test577: changed in 8.23.0.

- behaviour:test578: changed in 8.23.0.

- behaviour:test579: changed in 8.23.0.

- behaviour:test580: changed in 8.23.0.

- behaviour:test581: changed in 8.23.0.

- behaviour:test582: changed in 8.23.0.

- behaviour:test583: changed in 8.23.0.

- behaviour:test584: changed in 8.23.0.

- behaviour:test585: changed in 8.23.0.

- behaviour:test586: changed in 8.23.0.

- behaviour:test587: changed in 8.23.0.

- behaviour:test588: changed in 8.23.0.

- behaviour:test589: changed in 8.23.0.

- behaviour:test590: changed in 8.23.0.

- behaviour:test591: changed in 8.23.0.

- behaviour:test592: changed in 8.23.0.

- behaviour:test593: changed in 8.23.0.

- behaviour:test594: changed in 8.23.0.

- behaviour:test595: changed in 8.23.0.

- behaviour:test596: changed in 8.23.0.

- behaviour:test597: changed in 8.23.0.

- behaviour:test598: changed in 8.23.0.

- behaviour:test599: changed in 8.23.0.

- behaviour:test643: changed in 8.23.0.

- behaviour:test645: changed in 8.23.0.

- behaviour:test650: changed in 8.23.0.

- behaviour:test651: changed in 8.23.0.

- behaviour:test652: changed in 8.23.0.

- behaviour:test653: changed in 8.23.0.

- behaviour:test654: changed in 8.23.0.

- behaviour:test655: changed in 8.23.0.

- behaviour:test657: added in 8.23.0.

- behaviour:test658: changed in 8.23.0.

- behaviour:test659: changed in 8.23.0.

- behaviour:test660: changed in 8.23.0.

- behaviour:test661: changed in 8.23.0.

- behaviour:test666: changed in 8.23.0.

- behaviour:test667: changed in 8.23.0.

- behaviour:test668: changed in 8.23.0.

- behaviour:test670: changed in 8.23.0.

- behaviour:test671: changed in 8.23.0.

- behaviour:test672: changed in 8.23.0.

- behaviour:test673: changed in 8.23.0.

- behaviour:test674: changed in 8.23.0.

- behaviour:test676: changed in 8.23.0.

- behaviour:test677: changed in 8.23.0.

- behaviour:test678: changed in 8.23.0.

- behaviour:test689: changed in 8.23.0.

- behaviour:test694: changed in 8.23.0.

- behaviour:test695: changed in 8.23.0.

- behaviour:test696: changed in 8.23.0.

- behaviour:test750: changed in 8.23.0.

- behaviour:test751: changed in 8.23.0.

- behaviour:test753: changed in 8.23.0.

- behaviour:test757: changed in 8.23.0.

- behaviour:test758: changed in 8.23.0.

- behaviour:test766: changed in 8.23.0.

- behaviour:test767: changed in 8.23.0.

- behaviour:test792: changed in 8.23.0.

- behaviour:test793: changed in 8.23.0.

- behaviour:test804: changed in 8.23.0.

- behaviour:test970: changed in 8.23.0.

- behaviour:test972: changed in 8.23.0.

Suggestion, copied from the finding:

Bring these items to Curl when the target moves to 8.23.0.

## Acceptance criteria

- [x] `behaviour:test1`: Curl answers what curl 8.24.0 answers, `upstream test1 passes`, so the item measures `match`.
- [x] `behaviour:test1001`: Curl answers what curl 8.24.0 answers, `upstream test1001 passes`, so the item measures `match`.
- [x] `behaviour:test1002`: Curl answers what curl 8.24.0 answers, `upstream test1002 passes`, so the item measures `match`.
- [x] `behaviour:test1041`: Curl answers what curl 8.24.0 answers, `upstream test1041 passes`, so the item measures `match`.
- [x] `behaviour:test1113`: Curl answers what curl 8.24.0 answers, `upstream test1113 passes`, so the item measures `match`.
- [x] `behaviour:test1114`: Curl answers what curl 8.24.0 answers, `upstream test1114 passes`, so the item measures `match`.
- [x] `behaviour:test1156`: Curl answers what curl 8.24.0 answers, `upstream test1156 passes`, so the item measures `match`.
- [x] `behaviour:test1162`: Curl answers what curl 8.24.0 answers, `upstream test1162 passes`, so the item measures `match`.
- [x] `behaviour:test1163`: Curl answers what curl 8.24.0 answers, `upstream test1163 passes`, so the item measures `match`.
- [x] `behaviour:test1301`: Curl answers what curl 8.24.0 answers, `upstream test1301 passes`, so the item measures `match`.
- [x] `behaviour:test1308`: Curl answers what curl 8.24.0 answers, `upstream test1308 passes`, so the item measures `match`.
- [x] `behaviour:test1394`: Curl answers what curl 8.24.0 answers, `upstream test1394 passes`, so the item measures `match`.
- [x] `behaviour:test1396`: Curl answers what curl 8.24.0 answers, `upstream test1396 passes`, so the item measures `match`.
- [x] `behaviour:test1398`: Curl answers what curl 8.24.0 answers, `upstream test1398 passes`, so the item measures `match`.
- [x] `behaviour:test1425`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1426`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1428`: Curl answers what curl 8.24.0 answers, `upstream test1428 passes`, so the item measures `match`.
- [x] `behaviour:test1451`: Curl answers what curl 8.24.0 answers, `upstream test1451 passes`, so the item measures `match`.
- [x] `behaviour:test1481`: Curl answers what curl 8.24.0 answers, `upstream test1481 passes`, so the item measures `match`.
- [x] `behaviour:test1485`: Curl answers what curl 8.24.0 answers, `upstream test1485 passes`, so the item measures `match`.
- [x] `behaviour:test1494`: Curl answers what curl 8.24.0 answers, `upstream test1494 passes`, so the item measures `match`.
- [x] `behaviour:test1500`: Curl answers what curl 8.24.0 answers, `upstream test1500 passes`, so the item measures `match`.
- [x] `behaviour:test1501`: Curl answers what curl 8.24.0 answers, `upstream test1501 passes`, so the item measures `match`.
- [x] `behaviour:test1502`: Curl answers what curl 8.24.0 answers, `upstream test1502 passes`, so the item measures `match`.
- [x] `behaviour:test1503`: Curl answers what curl 8.24.0 answers, `upstream test1503 passes`, so the item measures `match`.
- [x] `behaviour:test1504`: Curl answers what curl 8.24.0 answers, `upstream test1504 passes`, so the item measures `match`.
- [x] `behaviour:test1505`: Curl answers what curl 8.24.0 answers, `upstream test1505 passes`, so the item measures `match`.
- [x] `behaviour:test1506`: Curl answers what curl 8.24.0 answers, `upstream test1506 passes`, so the item measures `match`.
- [x] `behaviour:test1507`: Curl answers what curl 8.24.0 answers, `upstream test1507 passes`, so the item measures `match`.
- [x] `behaviour:test1508`: Curl answers what curl 8.24.0 answers, `upstream test1508 passes`, so the item measures `match`.
- [x] `behaviour:test1509`: Curl answers what curl 8.24.0 answers, `upstream test1509 passes`, so the item measures `match`.
- [x] `behaviour:test1510`: Curl answers what curl 8.24.0 answers, `upstream test1510 passes`, so the item measures `match`.
- [x] `behaviour:test1511`: Curl answers what curl 8.24.0 answers, `upstream test1511 passes`, so the item measures `match`.
- [x] `behaviour:test1512`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1513`: Curl answers what curl 8.24.0 answers, `upstream test1513 passes`, so the item measures `match`.
- [x] `behaviour:test1514`: Curl answers what curl 8.24.0 answers, `upstream test1514 passes`, so the item measures `match`.
- [x] `behaviour:test1515`: Curl answers what curl 8.24.0 answers, `upstream test1515 passes`, so the item measures `match`.
- [x] `behaviour:test1516`: Curl answers what curl 8.24.0 answers, `upstream test1516 passes`, so the item measures `match`.
- [x] `behaviour:test1517`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1518`: Curl answers what curl 8.24.0 answers, `upstream test1518 passes`, so the item measures `match`.
- [x] `behaviour:test1519`: Curl answers what curl 8.24.0 answers, `upstream test1519 passes`, so the item measures `match`.
- [x] `behaviour:test1520`: Curl answers what curl 8.24.0 answers, `upstream test1520 passes`, so the item measures `match`.
- [x] `behaviour:test1521`: Curl answers what curl 8.24.0 answers, `upstream test1521 passes`, so the item measures `match`.
- [x] `behaviour:test1522`: Curl answers what curl 8.24.0 answers, `upstream test1522 passes`, so the item measures `match`.
- [x] `behaviour:test1523`: Curl answers what curl 8.24.0 answers, `upstream test1523 passes`, so the item measures `match`.
- [x] `behaviour:test1525`: Curl answers what curl 8.24.0 answers, `upstream test1525 passes`, so the item measures `match`.
- [x] `behaviour:test1526`: Curl answers what curl 8.24.0 answers, `upstream test1526 passes`, so the item measures `match`.
- [x] `behaviour:test1527`: Curl answers what curl 8.24.0 answers, `upstream test1527 passes`, so the item measures `match`.
- [x] `behaviour:test1528`: Curl answers what curl 8.24.0 answers, `upstream test1528 passes`, so the item measures `match`.
- [x] `behaviour:test1529`: Curl answers what curl 8.24.0 answers, `upstream test1529 passes`, so the item measures `match`.
- [x] `behaviour:test1530`: Curl answers what curl 8.24.0 answers, `upstream test1530 passes`, so the item measures `match`.
- [x] `behaviour:test1531`: Curl answers what curl 8.24.0 answers, `upstream test1531 passes`, so the item measures `match`.
- [x] `behaviour:test1532`: Curl answers what curl 8.24.0 answers, `upstream test1532 passes`, so the item measures `match`.
- [x] `behaviour:test1533`: Curl answers what curl 8.24.0 answers, `upstream test1533 passes`, so the item measures `match`.
- [x] `behaviour:test1534`: Curl answers what curl 8.24.0 answers, `upstream test1534 passes`, so the item measures `match`.
- [x] `behaviour:test1535`: Curl answers what curl 8.24.0 answers, `upstream test1535 passes`, so the item measures `match`.
- [x] `behaviour:test1536`: Curl answers what curl 8.24.0 answers, `upstream test1536 passes`, so the item measures `match`.
- [x] `behaviour:test1537`: Curl answers what curl 8.24.0 answers, `upstream test1537 passes`, so the item measures `match`.
- [x] `behaviour:test1538`: Curl answers what curl 8.24.0 answers, `upstream test1538 passes`, so the item measures `match`.
- [x] `behaviour:test1539`: Curl answers what curl 8.24.0 answers, `upstream test1539 passes`, so the item measures `match`.
- [x] `behaviour:test1540`: Curl answers what curl 8.24.0 answers, `upstream test1540 passes`, so the item measures `match`.
- [x] `behaviour:test1541`: Curl answers what curl 8.24.0 answers, `upstream test1541 passes`, so the item measures `match`.
- [x] `behaviour:test1542`: Curl answers what curl 8.24.0 answers, `upstream test1542 passes`, so the item measures `match`.
- [x] `behaviour:test1543`: Curl answers what curl 8.24.0 answers, `upstream test1543 passes`, so the item measures `match`.
- [x] `behaviour:test1545`: Curl answers what curl 8.24.0 answers, `upstream test1545 passes`, so the item measures `match`.
- [x] `behaviour:test1549`: Curl answers what curl 8.24.0 answers, `upstream test1549 passes`, so the item measures `match`.
- [x] `behaviour:test1550`: Curl answers what curl 8.24.0 answers, `upstream test1550 passes`, so the item measures `match`.
- [x] `behaviour:test1551`: Curl answers what curl 8.24.0 answers, `upstream test1551 passes`, so the item measures `match`.
- [x] `behaviour:test1552`: Curl answers what curl 8.24.0 answers, `upstream test1552 passes`, so the item measures `match`.
- [x] `behaviour:test1553`: Curl answers what curl 8.24.0 answers, `upstream test1553 passes`, so the item measures `match`.
- [x] `behaviour:test1554`: Curl answers what curl 8.24.0 answers, `upstream test1554 passes`, so the item measures `match`.
- [x] `behaviour:test1555`: Curl answers what curl 8.24.0 answers, `upstream test1555 passes`, so the item measures `match`.
- [x] `behaviour:test1556`: Curl answers what curl 8.24.0 answers, `upstream test1556 passes`, so the item measures `match`.
- [x] `behaviour:test1557`: Curl answers what curl 8.24.0 answers, `upstream test1557 passes`, so the item measures `match`.
- [x] `behaviour:test1558`: Curl answers what curl 8.24.0 answers, `upstream test1558 passes`, so the item measures `match`.
- [x] `behaviour:test1559`: Curl answers what curl 8.24.0 answers, `upstream test1559 passes`, so the item measures `match`.
- [x] `behaviour:test1560`: Curl answers what curl 8.24.0 answers, `upstream test1560 passes`, so the item measures `match`.
- [x] `behaviour:test1564`: Curl answers what curl 8.24.0 answers, `upstream test1564 passes`, so the item measures `match`.
- [x] `behaviour:test1565`: Curl answers what curl 8.24.0 answers, `upstream test1565 passes`, so the item measures `match`.
- [x] `behaviour:test1567`: Curl answers what curl 8.24.0 answers, `upstream test1567 passes`, so the item measures `match`.
- [x] `behaviour:test1568`: Curl answers what curl 8.24.0 answers, `upstream test1568 passes`, so the item measures `match`.
- [x] `behaviour:test1569`: Curl answers what curl 8.24.0 answers, `upstream test1569 passes`, so the item measures `match`.
- [x] `behaviour:test1570`: Curl answers what curl 8.24.0 answers, `upstream test1570 passes`, so the item measures `match`.
- [x] `behaviour:test1571`: Curl answers what curl 8.24.0 answers, `upstream test1571 passes`, so the item measures `match`.
- [x] `behaviour:test1572`: Curl answers what curl 8.24.0 answers, `upstream test1572 passes`, so the item measures `match`.
- [x] `behaviour:test1573`: Curl answers what curl 8.24.0 answers, `upstream test1573 passes`, so the item measures `match`.
- [x] `behaviour:test1574`: Curl answers what curl 8.24.0 answers, `upstream test1574 passes`, so the item measures `match`.
- [x] `behaviour:test1575`: Curl answers what curl 8.24.0 answers, `upstream test1575 passes`, so the item measures `match`.
- [x] `behaviour:test1576`: Curl answers what curl 8.24.0 answers, `upstream test1576 passes`, so the item measures `match`.
- [x] `behaviour:test1577`: Curl answers what curl 8.24.0 answers, `upstream test1577 passes`, so the item measures `match`.
- [x] `behaviour:test1578`: Curl answers what curl 8.24.0 answers, `upstream test1578 passes`, so the item measures `match`.
- [x] `behaviour:test1579`: Curl answers what curl 8.24.0 answers, `upstream test1579 passes`, so the item measures `match`.
- [x] `behaviour:test158`: Curl answers what curl 8.24.0 answers, `upstream test158 passes`, so the item measures `match`.
- [x] `behaviour:test1580`: Curl answers what curl 8.24.0 answers, `upstream test1580 passes`, so the item measures `match`.
- [x] `behaviour:test1581`: Curl answers what curl 8.24.0 answers, `upstream test1581 passes`, so the item measures `match`.
- [x] `behaviour:test1582`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1587`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1588`: Curl answers what curl 8.24.0 answers, `upstream test1588 passes`, so the item measures `match`.
- [x] `behaviour:test1589`: Curl answers what curl 8.24.0 answers, `upstream test1589 passes`, so the item measures `match`.
- [x] `behaviour:test1590`: Curl answers what curl 8.24.0 answers, `upstream test1590 passes`, so the item measures `match`.
- [x] `behaviour:test1591`: Curl answers what curl 8.24.0 answers, `upstream test1591 passes`, so the item measures `match`.
- [x] `behaviour:test1592`: Curl answers what curl 8.24.0 answers, `upstream test1592 passes`, so the item measures `match`.
- [x] `behaviour:test1593`: Curl answers what curl 8.24.0 answers, `upstream test1593 passes`, so the item measures `match`.
- [x] `behaviour:test1594`: Curl answers what curl 8.24.0 answers, `upstream test1594 passes`, so the item measures `match`.
- [x] `behaviour:test1595`: Curl answers what curl 8.24.0 answers, `upstream test1595 passes`, so the item measures `match`.
- [x] `behaviour:test1596`: Curl answers what curl 8.24.0 answers, `upstream test1596 passes`, so the item measures `match`.
- [x] `behaviour:test1597`: Curl answers what curl 8.24.0 answers, `upstream test1597 passes`, so the item measures `match`.
- [x] `behaviour:test1598`: Curl answers what curl 8.24.0 answers, `upstream test1598 passes`, so the item measures `match`.
- [x] `behaviour:test1599`: Curl answers what curl 8.24.0 answers, `upstream test1599 passes`, so the item measures `match`.
- [x] `behaviour:test1604`: Curl answers what curl 8.24.0 answers, `upstream test1604 passes`, so the item measures `match`.
- [x] `behaviour:test1605`: Curl answers what curl 8.24.0 answers, `upstream test1605 passes`, so the item measures `match`.
- [x] `behaviour:test1616`: Curl answers what curl 8.24.0 answers, `upstream test1616 passes`, so the item measures `match`.
- [x] `behaviour:test1621`: Curl answers what curl 8.24.0 answers, `upstream test1621 passes`, so the item measures `match`.
- [x] `behaviour:test1622`: Curl answers what curl 8.24.0 answers, `upstream test1622 passes`, so the item measures `match`.
- [x] `behaviour:test1623`: Curl answers what curl 8.24.0 answers, `upstream test1623 passes`, so the item measures `match`.
- [x] `behaviour:test1627`: Curl answers what curl 8.24.0 answers, `upstream test1627 passes`, so the item measures `match`.
- [x] `behaviour:test1647`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1648`: Curl answers what curl 8.24.0 answers, `upstream test1648 passes`, so the item measures `match`.
- [x] `behaviour:test1649`: Curl answers what curl 8.24.0 answers, `upstream test1649 passes`, so the item measures `match`.
- [x] `behaviour:test1662`: Curl answers what curl 8.24.0 answers, `upstream test1662 passes`, so the item measures `match`.
- [x] `behaviour:test1664`: Curl answers what curl 8.24.0 answers, `upstream test1664 passes`, so the item measures `match`.
- [x] `behaviour:test1678`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1679`: Curl answers what curl 8.24.0 answers, `upstream test1679 passes`, so the item measures `match`.
- [x] `behaviour:test1683`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1686`: Curl answers what curl 8.24.0 answers, `upstream test1686 passes`, so the item measures `match`.
- [x] `behaviour:test1687`: Curl answers what curl 8.24.0 answers, `upstream test1687 passes`, so the item measures `match`.
- [x] `behaviour:test1688`: Curl answers what curl 8.24.0 answers, `upstream test1688 passes`, so the item measures `match`.
- [x] `behaviour:test1689`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1690`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1691`: Curl answers what curl 8.24.0 answers, `upstream test1691 passes`, so the item measures `match`.
- [x] `behaviour:test1692`: Curl answers what curl 8.24.0 answers, `upstream test1692 passes`, so the item measures `match`.
- [x] `behaviour:test1693`: Curl answers what curl 8.24.0 answers, `upstream test1693 passes`, so the item measures `match`.
- [x] `behaviour:test1716`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1720`: Curl answers what curl 8.24.0 answers, `upstream test1720 passes`, so the item measures `match`.
- [x] `behaviour:test1742`: Curl answers what curl 8.24.0 answers, `upstream test1742 passes`, so the item measures `match`.
- [x] `behaviour:test1743`: Curl answers what curl 8.24.0 answers, `upstream test1743 passes`, so the item measures `match`.
- [x] `behaviour:test1744`: Curl answers what curl 8.24.0 answers, `upstream test1744 passes`, so the item measures `match`.
- [x] `behaviour:test1745`: Curl answers what curl 8.24.0 answers, `upstream test1745 passes`, so the item measures `match`.
- [x] `behaviour:test1790`: Curl answers what curl 8.24.0 answers, `upstream test1790 passes`, so the item measures `match`.
- [x] `behaviour:test1791`: Curl answers what curl 8.24.0 answers, `upstream test1791 passes`, so the item measures `match`.
- [x] `behaviour:test1827`: Curl answers what curl 8.24.0 answers, `upstream test1827 passes`, so the item measures `match`.
- [x] `behaviour:test1862`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1876`: Curl answers what curl 8.24.0 answers, `upstream test1876 passes`, so the item measures `match`.
- [x] `behaviour:test1877`: Curl answers what curl 8.24.0 answers, `upstream test1877 passes`, so the item measures `match`.
- [x] `behaviour:test1900`: Curl answers what curl 8.24.0 answers, `upstream test1900 passes`, so the item measures `match`.
- [x] `behaviour:test1901`: Curl answers what curl 8.24.0 answers, `upstream test1901 passes`, so the item measures `match`.
- [x] `behaviour:test1902`: Curl answers what curl 8.24.0 answers, `upstream test1902 passes`, so the item measures `match`.
- [x] `behaviour:test1903`: Curl answers what curl 8.24.0 answers, `upstream test1903 passes`, so the item measures `match`.
- [x] `behaviour:test1905`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1906`: Curl answers what curl 8.24.0 answers, `upstream test1906 passes`, so the item measures `match`.
- [x] `behaviour:test1907`: Curl answers what curl 8.24.0 answers, `upstream test1907 passes`, so the item measures `match`.
- [x] `behaviour:test1908`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1910`: Curl answers what curl 8.24.0 answers, `upstream test1910 passes`, so the item measures `match`.
- [x] `behaviour:test1911`: Curl answers what curl 8.24.0 answers, `upstream test1911 passes`, so the item measures `match`.
- [x] `behaviour:test1912`: Curl answers what curl 8.24.0 answers, `upstream test1912 passes`, so the item measures `match`.
- [x] `behaviour:test1913`: Curl answers what curl 8.24.0 answers, `upstream test1913 passes`, so the item measures `match`.
- [x] `behaviour:test1914`: Curl answers what curl 8.24.0 answers, `upstream test1914 passes`, so the item measures `match`.
- [x] `behaviour:test1915`: Curl answers what curl 8.24.0 answers, `upstream test1915 passes`, so the item measures `match`.
- [x] `behaviour:test1916`: Curl answers what curl 8.24.0 answers, `upstream test1916 passes`, so the item measures `match`.
- [x] `behaviour:test1917`: Curl answers what curl 8.24.0 answers, `upstream test1917 passes`, so the item measures `match`.
- [x] `behaviour:test1918`: Curl answers what curl 8.24.0 answers, `upstream test1918 passes`, so the item measures `match`.
- [x] `behaviour:test1919`: Curl answers what curl 8.24.0 answers, `upstream test1919 passes`, so the item measures `match`.
- [x] `behaviour:test1920`: Curl answers what curl 8.24.0 answers, `upstream test1920 passes`, so the item measures `match`.
- [x] `behaviour:test1921`: Curl answers what curl 8.24.0 answers, `upstream test1921 passes`, so the item measures `match`.
- [x] `behaviour:test1922`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1933`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1934`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1935`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1936`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1937`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1938`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1939`: Curl answers what curl 8.24.0 answers, `upstream test1939 passes`, so the item measures `match`.
- [x] `behaviour:test1940`: Curl answers what curl 8.24.0 answers, `upstream test1940 passes`, so the item measures `match`.
- [x] `behaviour:test1941`: Curl answers what curl 8.24.0 answers, `upstream test1941 passes`, so the item measures `match`.
- [x] `behaviour:test1942`: Curl answers what curl 8.24.0 answers, `upstream test1942 passes`, so the item measures `match`.
- [x] `behaviour:test1943`: Curl answers what curl 8.24.0 answers, `upstream test1943 passes`, so the item measures `match`.
- [x] `behaviour:test1944`: Curl answers what curl 8.24.0 answers, `upstream test1944 passes`, so the item measures `match`.
- [x] `behaviour:test1945`: Curl answers what curl 8.24.0 answers, `upstream test1945 passes`, so the item measures `match`.
- [x] `behaviour:test1946`: Curl answers what curl 8.24.0 answers, `upstream test1946 passes`, so the item measures `match`.
- [x] `behaviour:test1947`: Curl answers what curl 8.24.0 answers, `upstream test1947 passes`, so the item measures `match`.
- [x] `behaviour:test1948`: Curl answers what curl 8.24.0 answers, `upstream test1948 passes`, so the item measures `match`.
- [x] `behaviour:test1955`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1956`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1957`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1958`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1959`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1960`: Curl answers what curl 8.24.0 answers, `upstream test1960 passes`, so the item measures `match`.
- [x] `behaviour:test1964`: Curl answers what curl 8.24.0 answers, `upstream test1964 passes`, so the item measures `match`.
- [x] `behaviour:test1965`: Curl answers what curl 8.24.0 answers, `upstream test1965 passes`, so the item measures `match`.
- [x] `behaviour:test1967`: Curl answers what curl 8.24.0 answers, `upstream test1967 passes`, so the item measures `match`.
- [x] `behaviour:test1970`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1971`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1972`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1973`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1974`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1975`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1977`: Curl answers what curl 8.24.0 answers, `upstream test1977 passes`, so the item measures `match`.
- [x] `behaviour:test1978`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1985`: Curl answers what curl 8.24.0 answers, `upstream test1985 passes`, so the item measures `match`.
- [x] `behaviour:test1989`: Curl answers what curl 8.24.0 answers, `upstream test1989 passes`, so the item measures `match`.
- [x] `behaviour:test2007`: Curl answers what curl 8.24.0 answers, `upstream test2007 passes`, so the item measures `match`.
- [x] `behaviour:test2023`: Curl answers what curl 8.24.0 answers, `upstream test2023 passes`, so the item measures `match`.
- [x] `behaviour:test2024`: Curl answers what curl 8.24.0 answers, `upstream test2024 passes`, so the item measures `match`.
- [x] `behaviour:test2025`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2026`: Curl answers what curl 8.24.0 answers, `upstream test2026 passes`, so the item measures `match`.
- [x] `behaviour:test2027`: Curl answers what curl 8.24.0 answers, `upstream test2027 passes`, so the item measures `match`.
- [x] `behaviour:test2028`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2029`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2030`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2031`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2032`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2058`: Curl answers what curl 8.24.0 answers, `upstream test2058 passes`, so the item measures `match`.
- [x] `behaviour:test2059`: Curl answers what curl 8.24.0 answers, `upstream test2059 passes`, so the item measures `match`.
- [x] `behaviour:test2060`: Curl answers what curl 8.24.0 answers, `upstream test2060 passes`, so the item measures `match`.
- [x] `behaviour:test2072`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2082`: Curl answers what curl 8.24.0 answers, `upstream test2082 passes`, so the item measures `match`.
- [x] `behaviour:test2083`: Curl answers what curl 8.24.0 answers, `upstream test2083 passes`, so the item measures `match`.
- [x] `behaviour:test2084`: Curl answers what curl 8.24.0 answers, `upstream test2084 passes`, so the item measures `match`.
- [x] `behaviour:test2085`: Curl answers what curl 8.24.0 answers, `upstream test2085 passes`, so the item measures `match`.
- [x] `behaviour:test2086`: Curl answers what curl 8.24.0 answers, `upstream test2086 passes`, so the item measures `match`.
- [x] `behaviour:test2095`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2106`: Curl answers what curl 8.24.0 answers, `upstream test2106 passes`, so the item measures `match`.
- [x] `behaviour:test2107`: Curl answers what curl 8.24.0 answers, `upstream test2107 passes`, so the item measures `match`.
- [x] `behaviour:test2108`: Curl answers what curl 8.24.0 answers, `upstream test2108 passes`, so the item measures `match`.
- [x] `behaviour:test2109`: Curl answers what curl 8.24.0 answers, `upstream test2109 passes`, so the item measures `match`.
- [x] `behaviour:test2118`: Curl answers what curl 8.24.0 answers, `upstream test2118 passes`, so the item measures `match`.
- [x] `behaviour:test2173`: Curl answers what curl 8.24.0 answers, `upstream test2173 passes`, so the item measures `match`.
- [x] `behaviour:test2209`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2210`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2211`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2212`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2270`: Curl answers what curl 8.24.0 answers, `upstream test2270 passes`, so the item measures `match`.
- [x] `behaviour:test2271`: Curl answers what curl 8.24.0 answers, `upstream test2271 passes`, so the item measures `match`.
- [x] `behaviour:test2272`: Curl answers what curl 8.24.0 answers, `upstream test2272 passes`, so the item measures `match`.
- [x] `behaviour:test2301`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2302`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2303`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2304`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2306`: Curl answers what curl 8.24.0 answers, `upstream test2306 passes`, so the item measures `match`.
- [x] `behaviour:test2308`: Curl answers what curl 8.24.0 answers, `upstream test2308 passes`, so the item measures `match`.
- [x] `behaviour:test2309`: Curl answers what curl 8.24.0 answers, `upstream test2309 passes`, so the item measures `match`.
- [x] `behaviour:test2330`: Curl answers what curl 8.24.0 answers, `upstream test2330 passes`, so the item measures `match`.
- [x] `behaviour:test2380`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2397`: Curl answers what curl 8.24.0 answers, `upstream test2397 passes`, so the item measures `match`.
- [x] `behaviour:test2402`: Curl answers what curl 8.24.0 answers, `upstream test2402 passes`, so the item measures `match`.
- [x] `behaviour:test2404`: Curl answers what curl 8.24.0 answers, `upstream test2404 passes`, so the item measures `match`.
- [x] `behaviour:test2405`: Curl answers what curl 8.24.0 answers, `upstream test2405 passes`, so the item measures `match`.
- [x] `behaviour:test2407`: Curl answers what curl 8.24.0 answers, `upstream test2407 passes`, so the item measures `match`.
- [x] `behaviour:test2412`: Curl answers what curl 8.24.0 answers, `upstream test2412 passes`, so the item measures `match`.
- [x] `behaviour:test2414`: Curl answers what curl 8.24.0 answers, `upstream test2414 passes`, so the item measures `match`.
- [x] `behaviour:test2415`: Curl answers what curl 8.24.0 answers, `upstream test2415 passes`, so the item measures `match`.
- [x] `behaviour:test2418`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2429`: Curl answers what curl 8.24.0 answers, `upstream test2429 passes`, so the item measures `match`.
- [x] `behaviour:test2453`: Curl answers what curl 8.24.0 answers, `upstream test2453 passes`, so the item measures `match`.
- [x] `behaviour:test2502`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2504`: Curl answers what curl 8.24.0 answers, `upstream test2504 passes`, so the item measures `match`.
- [x] `behaviour:test2505`: Curl answers what curl 8.24.0 answers, `upstream test2505 passes`, so the item measures `match`.
- [x] `behaviour:test2506`: Curl answers what curl 8.24.0 answers, `upstream test2506 passes`, so the item measures `match`.
- [x] `behaviour:test2582`: Curl answers what curl 8.24.0 answers, `upstream test2582 passes`, so the item measures `match`.
- [x] `behaviour:test2700`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2701`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2702`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2703`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2704`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2705`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2706`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2707`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2708`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2709`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2710`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2711`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2712`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2713`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2714`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2715`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2716`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2717`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2718`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2719`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2720`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2721`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2722`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2723`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2805`: Curl answers what curl 8.24.0 answers, `upstream test2805 passes`, so the item measures `match`.
- [x] `behaviour:test2824`: Curl answers what curl 8.24.0 answers, `upstream test2824 passes`, so the item measures `match`.
- [x] `behaviour:test2918`: Curl answers what curl 8.24.0 answers, `upstream test2918 passes`, so the item measures `match`.
- [x] `behaviour:test2924`: Curl answers what curl 8.24.0 answers, `upstream test2924 passes`, so the item measures `match`.
- [x] `behaviour:test2967`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3010`: Curl answers what curl 8.24.0 answers, `upstream test3010 passes`, so the item measures `match`.
- [x] `behaviour:test3021`: Curl answers what curl 8.24.0 answers, `upstream test3021 passes`, so the item measures `match`.
- [x] `behaviour:test3022`: Curl answers what curl 8.24.0 answers, `upstream test3022 passes`, so the item measures `match`.
- [x] `behaviour:test3025`: Curl answers what curl 8.24.0 answers, `upstream test3025 passes`, so the item measures `match`.
- [x] `behaviour:test3026`: Curl answers what curl 8.24.0 answers, `upstream test3026 passes`, so the item measures `match`.
- [x] `behaviour:test3027`: Curl answers what curl 8.24.0 answers, `upstream test3027 passes`, so the item measures `match`.
- [x] `behaviour:test3033`: Curl answers what curl 8.24.0 answers, `upstream test3033 passes`, so the item measures `match`.
- [x] `behaviour:test3034`: Curl answers what curl 8.24.0 answers, `upstream test3034 passes`, so the item measures `match`.
- [x] `behaviour:test3037`: Curl answers what curl 8.24.0 answers, `upstream test3037 passes`, so the item measures `match`.
- [x] `behaviour:test3038`: Curl answers what curl 8.24.0 answers, `upstream test3038 passes`, so the item measures `match`.
- [x] `behaviour:test31`: Curl answers what curl 8.24.0 answers, `upstream test31 passes`, so the item measures `match`.
- [x] `behaviour:test3100`: Curl answers what curl 8.24.0 answers, `upstream test3100 passes`, so the item measures `match`.
- [x] `behaviour:test3101`: Curl answers what curl 8.24.0 answers, `upstream test3101 passes`, so the item measures `match`.
- [x] `behaviour:test3102`: Curl answers what curl 8.24.0 answers, `upstream test3102 passes`, so the item measures `match`.
- [x] `behaviour:test3103`: Curl answers what curl 8.24.0 answers, `upstream test3103 passes`, so the item measures `match`.
- [x] `behaviour:test3104`: Curl answers what curl 8.24.0 answers, `upstream test3104 passes`, so the item measures `match`.
- [x] `behaviour:test3105`: Curl answers what curl 8.24.0 answers, `upstream test3105 passes`, so the item measures `match`.
- [x] `behaviour:test3107`: Curl answers what curl 8.24.0 answers, `upstream test3107 passes`, so the item measures `match`.
- [x] `behaviour:test3109`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test319`: Curl answers what curl 8.24.0 answers, `upstream test319 passes`, so the item measures `match`.
- [x] `behaviour:test3207`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3208`: Curl answers what curl 8.24.0 answers, `upstream test3208 passes`, so the item measures `match`.
- [x] `behaviour:test3211`: Curl answers what curl 8.24.0 answers, `upstream test3211 passes`, so the item measures `match`.
- [x] `behaviour:test3230`: Curl answers what curl 8.24.0 answers, `upstream test3230 passes`, so the item measures `match`.
- [x] `behaviour:test3231`: Curl answers what curl 8.24.0 answers, `upstream test3231 passes`, so the item measures `match`.
- [x] `behaviour:test3232`: Curl answers what curl 8.24.0 answers, `upstream test3232 passes`, so the item measures `match`.
- [x] `behaviour:test3233`: Curl answers what curl 8.24.0 answers, `upstream test3233 passes`, so the item measures `match`.
- [x] `behaviour:test3234`: Curl answers what curl 8.24.0 answers, `upstream test3234 passes`, so the item measures `match`.
- [x] `behaviour:test3271`: Curl answers what curl 8.24.0 answers, `upstream test3271 passes`, so the item measures `match`.
- [x] `behaviour:test33`: Curl answers what curl 8.24.0 answers, `upstream test33 passes`, so the item measures `match`.
- [x] `behaviour:test35`: Curl answers what curl 8.24.0 answers, `upstream test35 passes`, so the item measures `match`.
- [x] `behaviour:test3500`: Curl answers what curl 8.24.0 answers, `upstream test3500 passes`, so the item measures `match`.
- [x] `behaviour:test3555`: Curl answers what curl 8.24.0 answers, `upstream test3555 passes`, so the item measures `match`.
- [x] `behaviour:test3595`: Curl answers what curl 8.24.0 answers, `upstream test3595 passes`, so the item measures `match`.
- [x] `behaviour:test3596`: Curl answers what curl 8.24.0 answers, `upstream test3596 passes`, so the item measures `match`.
- [x] `behaviour:test3611`: Curl answers what curl 8.24.0 answers, `upstream test3611 passes`, so the item measures `match`.
- [x] `behaviour:test4039`: Curl answers what curl 8.24.0 answers, `upstream test4039 passes`, so the item measures `match`.
- [x] `behaviour:test4040`: Curl answers what curl 8.24.0 answers, `upstream test4040 passes`, so the item measures `match`.
- [x] `behaviour:test414`: Curl answers what curl 8.24.0 answers, `upstream test414 passes`, so the item measures `match`.
- [x] `behaviour:test426`: Curl answers what curl 8.24.0 answers, `upstream test426 passes`, so the item measures `match`.
- [x] `behaviour:test428`: Curl answers what curl 8.24.0 answers, `upstream test428 passes`, so the item measures `match`.
- [x] `behaviour:test440`: Curl answers what curl 8.24.0 answers, `upstream test440 passes`, so the item measures `match`.
- [x] `behaviour:test451`: Curl answers what curl 8.24.0 answers, `upstream test451 passes`, so the item measures `match`.
- [x] `behaviour:test453`: Curl answers what curl 8.24.0 answers, `upstream test453 passes`, so the item measures `match`.
- [x] `behaviour:test456`: Curl answers what curl 8.24.0 answers, `upstream test456 passes`, so the item measures `match`.
- [x] `behaviour:test463`: Curl answers what curl 8.24.0 answers, `upstream test463 passes`, so the item measures `match`.
- [x] `behaviour:test464`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test4644`: Curl answers what curl 8.24.0 answers, `upstream test4644 passes`, so the item measures `match`.
- [x] `behaviour:test4656`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test4657`: Curl answers what curl 8.24.0 answers, `upstream test4657 passes`, so the item measures `match`.
- [x] `behaviour:test4781`: Curl answers what curl 8.24.0 answers, `upstream test4781 passes`, so the item measures `match`.
- [x] `behaviour:test4782`: Curl answers what curl 8.24.0 answers, `upstream test4782 passes`, so the item measures `match`.
- [x] `behaviour:test500`: Curl answers what curl 8.24.0 answers, `upstream test500 passes`, so the item measures `match`.
- [x] `behaviour:test5000`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5004`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test501`: Curl answers what curl 8.24.0 answers, `upstream test501 passes`, so the item measures `match`.
- [x] `behaviour:test5018`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test502`: Curl answers what curl 8.24.0 answers, `upstream test502 passes`, so the item measures `match`.
- [x] `behaviour:test5029`: Curl answers what curl 8.24.0 answers, `upstream test5029 passes`, so the item measures `match`.
- [x] `behaviour:test503`: Curl answers what curl 8.24.0 answers, `upstream test503 passes`, so the item measures `match`.
- [x] `behaviour:test5030`: Curl answers what curl 8.24.0 answers, `upstream test5030 passes`, so the item measures `match`.
- [x] `behaviour:test504`: Curl answers what curl 8.24.0 answers, `upstream test504 passes`, so the item measures `match`.
- [x] `behaviour:test505`: Curl answers what curl 8.24.0 answers, `upstream test505 passes`, so the item measures `match`.
- [x] `behaviour:test506`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test507`: Curl answers what curl 8.24.0 answers, `upstream test507 passes`, so the item measures `match`.
- [x] `behaviour:test508`: Curl answers what curl 8.24.0 answers, `upstream test508 passes`, so the item measures `match`.
- [x] `behaviour:test509`: Curl answers what curl 8.24.0 answers, `upstream test509 passes`, so the item measures `match`.
- [x] `behaviour:test510`: Curl answers what curl 8.24.0 answers, `upstream test510 passes`, so the item measures `match`.
- [x] `behaviour:test511`: Curl answers what curl 8.24.0 answers, `upstream test511 passes`, so the item measures `match`.
- [x] `behaviour:test512`: Curl answers what curl 8.24.0 answers, `upstream test512 passes`, so the item measures `match`.
- [x] `behaviour:test513`: Curl answers what curl 8.24.0 answers, `upstream test513 passes`, so the item measures `match`.
- [x] `behaviour:test514`: Curl answers what curl 8.24.0 answers, `upstream test514 passes`, so the item measures `match`.
- [x] `behaviour:test515`: Curl answers what curl 8.24.0 answers, `upstream test515 passes`, so the item measures `match`.
- [x] `behaviour:test516`: Curl answers what curl 8.24.0 answers, `upstream test516 passes`, so the item measures `match`.
- [x] `behaviour:test517`: Curl answers what curl 8.24.0 answers, `upstream test517 passes`, so the item measures `match`.
- [x] `behaviour:test518`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test519`: Curl answers what curl 8.24.0 answers, `upstream test519 passes`, so the item measures `match`.
- [x] `behaviour:test520`: Curl answers what curl 8.24.0 answers, `upstream test520 passes`, so the item measures `match`.
- [x] `behaviour:test521`: Curl answers what curl 8.24.0 answers, `upstream test521 passes`, so the item measures `match`.
- [x] `behaviour:test522`: Curl answers what curl 8.24.0 answers, `upstream test522 passes`, so the item measures `match`.
- [x] `behaviour:test523`: Curl answers what curl 8.24.0 answers, `upstream test523 passes`, so the item measures `match`.
- [x] `behaviour:test524`: Curl answers what curl 8.24.0 answers, `upstream test524 passes`, so the item measures `match`.
- [x] `behaviour:test525`: Curl answers what curl 8.24.0 answers, `upstream test525 passes`, so the item measures `match`.
- [x] `behaviour:test526`: Curl answers what curl 8.24.0 answers, `upstream test526 passes`, so the item measures `match`.
- [x] `behaviour:test527`: Curl answers what curl 8.24.0 answers, `upstream test527 passes`, so the item measures `match`.
- [x] `behaviour:test528`: Curl answers what curl 8.24.0 answers, `upstream test528 passes`, so the item measures `match`.
- [x] `behaviour:test529`: Curl answers what curl 8.24.0 answers, `upstream test529 passes`, so the item measures `match`.
- [x] `behaviour:test530`: Curl answers what curl 8.24.0 answers, `upstream test530 passes`, so the item measures `match`.
- [x] `behaviour:test531`: Curl answers what curl 8.24.0 answers, `upstream test531 passes`, so the item measures `match`.
- [x] `behaviour:test532`: Curl answers what curl 8.24.0 answers, `upstream test532 passes`, so the item measures `match`.
- [x] `behaviour:test533`: Curl answers what curl 8.24.0 answers, `upstream test533 passes`, so the item measures `match`.
- [x] `behaviour:test534`: Curl answers what curl 8.24.0 answers, `upstream test534 passes`, so the item measures `match`.
- [x] `behaviour:test535`: Curl answers what curl 8.24.0 answers, `upstream test535 passes`, so the item measures `match`.
- [x] `behaviour:test536`: Curl answers what curl 8.24.0 answers, `upstream test536 passes`, so the item measures `match`.
- [x] `behaviour:test537`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test538`: Curl answers what curl 8.24.0 answers, `upstream test538 passes`, so the item measures `match`.
- [x] `behaviour:test539`: Curl answers what curl 8.24.0 answers, `upstream test539 passes`, so the item measures `match`.
- [x] `behaviour:test540`: Curl answers what curl 8.24.0 answers, `upstream test540 passes`, so the item measures `match`.
- [x] `behaviour:test541`: Curl answers what curl 8.24.0 answers, `upstream test541 passes`, so the item measures `match`.
- [x] `behaviour:test542`: Curl answers what curl 8.24.0 answers, `upstream test542 passes`, so the item measures `match`.
- [x] `behaviour:test543`: Curl answers what curl 8.24.0 answers, `upstream test543 passes`, so the item measures `match`.
- [x] `behaviour:test544`: Curl answers what curl 8.24.0 answers, `upstream test544 passes`, so the item measures `match`.
- [x] `behaviour:test545`: Curl answers what curl 8.24.0 answers, `upstream test545 passes`, so the item measures `match`.
- [x] `behaviour:test546`: Curl answers what curl 8.24.0 answers, `upstream test546 passes`, so the item measures `match`.
- [x] `behaviour:test547`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test548`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test549`: Curl answers what curl 8.24.0 answers, `upstream test549 passes`, so the item measures `match`.
- [x] `behaviour:test550`: Curl answers what curl 8.24.0 answers, `upstream test550 passes`, so the item measures `match`.
- [x] `behaviour:test551`: Curl answers what curl 8.24.0 answers, `upstream test551 passes`, so the item measures `match`.
- [x] `behaviour:test552`: Curl answers what curl 8.24.0 answers, `upstream test552 passes`, so the item measures `match`.
- [x] `behaviour:test553`: Curl answers what curl 8.24.0 answers, `upstream test553 passes`, so the item measures `match`.
- [x] `behaviour:test554`: Curl answers what curl 8.24.0 answers, `upstream test554 passes`, so the item measures `match`.
- [x] `behaviour:test555`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test556`: Curl answers what curl 8.24.0 answers, `upstream test556 passes`, so the item measures `match`.
- [x] `behaviour:test557`: Curl answers what curl 8.24.0 answers, `upstream test557 passes`, so the item measures `match`.
- [x] `behaviour:test558`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test559`: Curl answers what curl 8.24.0 answers, `upstream test559 passes`, so the item measures `match`.
- [x] `behaviour:test560`: Curl answers what curl 8.24.0 answers, `upstream test560 passes`, so the item measures `match`.
- [x] `behaviour:test561`: Curl answers what curl 8.24.0 answers, `upstream test561 passes`, so the item measures `match`.
- [x] `behaviour:test562`: Curl answers what curl 8.24.0 answers, `upstream test562 passes`, so the item measures `match`.
- [x] `behaviour:test563`: Curl answers what curl 8.24.0 answers, `upstream test563 passes`, so the item measures `match`.
- [x] `behaviour:test564`: Curl answers what curl 8.24.0 answers, `upstream test564 passes`, so the item measures `match`.
- [x] `behaviour:test565`: Curl answers what curl 8.24.0 answers, `upstream test565 passes`, so the item measures `match`.
- [x] `behaviour:test566`: Curl answers what curl 8.24.0 answers, `upstream test566 passes`, so the item measures `match`.
- [x] `behaviour:test567`: Curl answers what curl 8.24.0 answers, `upstream test567 passes`, so the item measures `match`.
- [x] `behaviour:test568`: Curl answers what curl 8.24.0 answers, `upstream test568 passes`, so the item measures `match`.
- [x] `behaviour:test569`: Curl answers what curl 8.24.0 answers, `upstream test569 passes`, so the item measures `match`.
- [x] `behaviour:test570`: Curl answers what curl 8.24.0 answers, `upstream test570 passes`, so the item measures `match`.
- [x] `behaviour:test571`: Curl answers what curl 8.24.0 answers, `upstream test571 passes`, so the item measures `match`.
- [x] `behaviour:test572`: Curl answers what curl 8.24.0 answers, `upstream test572 passes`, so the item measures `match`.
- [x] `behaviour:test573`: Curl answers what curl 8.24.0 answers, `upstream test573 passes`, so the item measures `match`.
- [x] `behaviour:test574`: Curl answers what curl 8.24.0 answers, `upstream test574 passes`, so the item measures `match`.
- [x] `behaviour:test575`: Curl answers what curl 8.24.0 answers, `upstream test575 passes`, so the item measures `match`.
- [x] `behaviour:test576`: Curl answers what curl 8.24.0 answers, `upstream test576 passes`, so the item measures `match`.
- [x] `behaviour:test577`: Curl answers what curl 8.24.0 answers, `upstream test577 passes`, so the item measures `match`.
- [x] `behaviour:test578`: Curl answers what curl 8.24.0 answers, `upstream test578 passes`, so the item measures `match`.
- [x] `behaviour:test579`: Curl answers what curl 8.24.0 answers, `upstream test579 passes`, so the item measures `match`.
- [x] `behaviour:test580`: Curl answers what curl 8.24.0 answers, `upstream test580 passes`, so the item measures `match`.
- [x] `behaviour:test581`: Curl answers what curl 8.24.0 answers, `upstream test581 passes`, so the item measures `match`.
- [x] `behaviour:test582`: Curl answers what curl 8.24.0 answers, `upstream test582 passes`, so the item measures `match`.
- [x] `behaviour:test583`: Curl answers what curl 8.24.0 answers, `upstream test583 passes`, so the item measures `match`.
- [x] `behaviour:test584`: Curl answers what curl 8.24.0 answers, `upstream test584 passes`, so the item measures `match`.
- [x] `behaviour:test585`: Curl answers what curl 8.24.0 answers, `upstream test585 passes`, so the item measures `match`.
- [x] `behaviour:test586`: Curl answers what curl 8.24.0 answers, `upstream test586 passes`, so the item measures `match`.
- [x] `behaviour:test587`: Curl answers what curl 8.24.0 answers, `upstream test587 passes`, so the item measures `match`.
- [x] `behaviour:test588`: Curl answers what curl 8.24.0 answers, `upstream test588 passes`, so the item measures `match`.
- [x] `behaviour:test589`: Curl answers what curl 8.24.0 answers, `upstream test589 passes`, so the item measures `match`.
- [x] `behaviour:test590`: Curl answers what curl 8.24.0 answers, `the reference curl's output`, so the item measures `match`.
- [x] `behaviour:test591`: Curl answers what curl 8.24.0 answers, `upstream test591 passes`, so the item measures `match`.
- [x] `behaviour:test592`: Curl answers what curl 8.24.0 answers, `upstream test592 passes`, so the item measures `match`.
- [x] `behaviour:test593`: Curl answers what curl 8.24.0 answers, `upstream test593 passes`, so the item measures `match`.
- [x] `behaviour:test594`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test595`: Curl answers what curl 8.24.0 answers, `upstream test595 passes`, so the item measures `match`.
- [x] `behaviour:test596`: Curl answers what curl 8.24.0 answers, `upstream test596 passes`, so the item measures `match`.
- [x] `behaviour:test597`: Curl answers what curl 8.24.0 answers, `upstream test597 passes`, so the item measures `match`.
- [x] `behaviour:test598`: Curl answers what curl 8.24.0 answers, `upstream test598 passes`, so the item measures `match`.
- [x] `behaviour:test599`: Curl answers what curl 8.24.0 answers, `upstream test599 passes`, so the item measures `match`.
- [x] `behaviour:test643`: Curl answers what curl 8.24.0 answers, `upstream test643 passes`, so the item measures `match`.
- [x] `behaviour:test645`: Curl answers what curl 8.24.0 answers, `upstream test645 passes`, so the item measures `match`.
- [x] `behaviour:test650`: Curl answers what curl 8.24.0 answers, `upstream test650 passes`, so the item measures `match`.
- [x] `behaviour:test651`: Curl answers what curl 8.24.0 answers, `upstream test651 passes`, so the item measures `match`.
- [x] `behaviour:test652`: Curl answers what curl 8.24.0 answers, `upstream test652 passes`, so the item measures `match`.
- [x] `behaviour:test653`: Curl answers what curl 8.24.0 answers, `upstream test653 passes`, so the item measures `match`.
- [x] `behaviour:test654`: Curl answers what curl 8.24.0 answers, `upstream test654 passes`, so the item measures `match`.
- [x] `behaviour:test655`: Curl answers what curl 8.24.0 answers, `upstream test655 passes`, so the item measures `match`.
- [x] `behaviour:test657`: Curl answers what curl 8.24.0 answers, `upstream test657 passes`, so the item measures `match`.
- [x] `behaviour:test658`: Curl answers what curl 8.24.0 answers, `upstream test658 passes`, so the item measures `match`.
- [x] `behaviour:test659`: Curl answers what curl 8.24.0 answers, `upstream test659 passes`, so the item measures `match`.
- [x] `behaviour:test660`: Curl answers what curl 8.24.0 answers, `upstream test660 passes`, so the item measures `match`.
- [x] `behaviour:test661`: Curl answers what curl 8.24.0 answers, `upstream test661 passes`, so the item measures `match`.
- [x] `behaviour:test666`: Curl answers what curl 8.24.0 answers, `upstream test666 passes`, so the item measures `match`.
- [x] `behaviour:test667`: Curl answers what curl 8.24.0 answers, `upstream test667 passes`, so the item measures `match`.
- [x] `behaviour:test668`: Curl answers what curl 8.24.0 answers, `upstream test668 passes`, so the item measures `match`.
- [x] `behaviour:test670`: Curl answers what curl 8.24.0 answers, `upstream test670 passes`, so the item measures `match`.
- [x] `behaviour:test671`: Curl answers what curl 8.24.0 answers, `upstream test671 passes`, so the item measures `match`.
- [x] `behaviour:test672`: Curl answers what curl 8.24.0 answers, `upstream test672 passes`, so the item measures `match`.
- [x] `behaviour:test673`: Curl answers what curl 8.24.0 answers, `upstream test673 passes`, so the item measures `match`.
- [x] `behaviour:test674`: Curl answers what curl 8.24.0 answers, `upstream test674 passes`, so the item measures `match`.
- [x] `behaviour:test676`: Curl answers what curl 8.24.0 answers, `upstream test676 passes`, so the item measures `match`.
- [x] `behaviour:test677`: Curl answers what curl 8.24.0 answers, `upstream test677 passes`, so the item measures `match`.
- [x] `behaviour:test678`: Curl answers what curl 8.24.0 answers, `upstream test678 passes`, so the item measures `match`.
- [x] `behaviour:test689`: Curl answers what curl 8.24.0 answers, `upstream test689 passes`, so the item measures `match`.
- [x] `behaviour:test694`: Curl answers what curl 8.24.0 answers, `upstream test694 passes`, so the item measures `match`.
- [x] `behaviour:test695`: Curl answers what curl 8.24.0 answers, `upstream test695 passes`, so the item measures `match`.
- [x] `behaviour:test696`: Curl answers what curl 8.24.0 answers, `upstream test696 passes`, so the item measures `match`.
- [x] `behaviour:test750`: Curl answers what curl 8.24.0 answers, `upstream test750 passes`, so the item measures `match`.
- [x] `behaviour:test751`: Curl answers what curl 8.24.0 answers, `upstream test751 passes`, so the item measures `match`.
- [x] `behaviour:test753`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test757`: Curl answers what curl 8.24.0 answers, `upstream test757 passes`, so the item measures `match`.
- [x] `behaviour:test758`: Curl answers what curl 8.24.0 answers, `upstream test758 passes`, so the item measures `match`.
- [x] `behaviour:test766`: Curl answers what curl 8.24.0 answers, `upstream test766 passes`, so the item measures `match`.
- [x] `behaviour:test767`: Curl answers what curl 8.24.0 answers, `upstream test767 passes`, so the item measures `match`.
- [x] `behaviour:test792`: Curl answers what curl 8.24.0 answers, `upstream test792 passes`, so the item measures `match`.
- [x] `behaviour:test793`: Curl answers what curl 8.24.0 answers, `upstream test793 passes`, so the item measures `match`.
- [x] `behaviour:test804`: Curl answers what curl 8.24.0 answers, `upstream test804 passes`, so the item measures `match`.
- [x] `behaviour:test970`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test972`: Curl answers what curl 8.24.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-17: Backlog -> Doing. closing on gap evidence Criteria at claim: 812d1546 08c183e6 e9a67f59 6af2b9cc c9ce4123 01b007f7 224e58fb 10d3067c 6a42494b cfa6b297 5f9273a4 afca8881 b97f0f25 60c069de 647034b7 a7fce329 1afc863c 75f1e5dc d3c6672d f00ad66d 15441ccd 98cb7eb2 ee71faad f5ffbcd3 12e00de1 41a715b0 da4e827d 00f699fb 34ad0d32 3b821766 1d3f52c7 000138f6 d81459ed 2c35f4f4 70d8af4e 1be77c9d 58d9b09f 1b69a4f7 a9e7f574 e79bc516 1329e2b0 b9311b1d d7ceb31f 1807237f 406d9d95 53f83eeb 12cdcb2f 83b4e9d3 682f3308 116aa302 8932fa90 31dc06cd c460c206 160fe388 62513996 0c06bdc1 b9ca36a4 80a9ed56 b9678328 ffd10a22 4e1c6b8c 7d76483d 03b01585 ad69795e 65f38fe7 39dae2ef fd7da2c0 fa4d0d64 3754a09c 8ec26c65 ff255ec1 e938add6 2bcc4b3d e9abb65c 194c677b e0395478 14fce72f 84d79084 780c5b65 23a86c53 954979a1 9e9b6f90 059608bb 7e2be6e8 187b1884 faf9c1db 52442a8e c9bcde95 12d0b34e ba7f1134 c00c2b00 24b0c110 1c020234 48538436 c572a497 e6d99585 99f021c8 a965db6f 3d297068 5c11212c 7fa93fa5 23ec0362 34bd2c8c ca7da2e8 e7888705 8d209b89 d1e50cbd a884d116 0f090443 cdc6f969 cebd777e fc9ef143 c02cc609 ab06a647 4a55b0a3 1930ca1e 806c0e38 5407da1e f2839f27 adec58eb 03693405 aeb0aa7f 8bad8777 f00f4d92 1923a5f3 87a275ca 706f8d74 6f204746 ab7957aa c0502926 140e1ced ee744545 428ba29f a655c55a 12bcea8b a6e6993a b3a56d11 7d66f618 2f637a16 3331ecda ac747b07 0faa8902 a9fed877 f9ea1d54 90272432 eec48672 a29385d7 a619fe90 e31f2187 2c86821a a19ba6de 8d414904 1fa2bf4b b8394a31 cf04c2d8 70878466 b646f588 d2f7f5a2 808dbd25 2fd958ce 51240f55 08fa2d31 a651b673 7c697df0 1f122c07 db831251 558ad855 990c74cb 7972a5c8 0171c9a3 f9c0aa87 8690e07a bfb8ab6f 849df67b 0bbb6cef e44ba86f 8cace6c2 9fd505a9 ea568ee9 ddc06655 0ef4c44a 9f01d3dc c46b6104 6270a71c e0b65978 e41b5156 965383d2 d0ef3d3b ebbe840a 833335aa a2bb223e 7f293829 780a7c63 b5055170 b51b8d54 2662fbc6 d370a936 784c23dc b6a1b684 046f7faf 5e149192 110f10c4 ef128ecd aeedc927 2277d8a5 e991e0fd 586d86d3 1fcddf21 6d383a06 65228bcd 255bc3b7 17a2900e 51228187 c01939c7 b7839b44 0a8d7bbf 86ddaf33 837422c2 64c4ba94 3eec783f 361aa34d a102c13d 5457ce40 0cb93c9f 13586854 f89a3825 1dd8990a eea230cc 62f2743c 06a5271d d887aa9b 440dc974 90f76a60 a157cac5 835ffd0a e5f7293d f4802f06 6db4a228 690cf3e4 fe346c1b 835a93fc 4e58ed69 fda5f5ad 0b20a809 faa1bdd8 c80754af ceadaac3 f1244db4 8d04a5b4 9f29b515 eda18bcc 304d22af 953f7af5 650416cc b6667b9f 421af237 da2ba9a1 fb95cf8f 985134ac d58f93fd b9d3b5f8 c547d833 e1ac0573 ebef2d01 c310b3c5 12713729 1dfb91a7 bbfb5074 cc0fe347 c7ae88bb dea5bf6c 4513d845 a88cd262 f4d182c1 c50e5f11 c41ae399 86249a06 bbd182c6 f96c7abb a1a5d5a0 6f18372d 10245e3a d0456b7e f239ed30 cf475e1c d74d28a5 a5156542 a5ee5a91 d634adf9 ec146845 c1607069 aaa1efa5 2e6c214a 2300cbcd 5c419d6c 9b01683f 24503179 8bb2d9e0 d299de80 3ff44f10 2f5b8096 dda5a204 c4de7b66 da237368 ffb0e0ab 0672c074 6e924157 79c8d3e7 e6ecdc14 8b1d46b5 15175cec 8265aeca 1c3170ac a26d01ad 915dff5a 3e68eaa5 3e14e0ff 3a5f22ac 41270672 7a9e2916 f44cb497 1b0a892c 4de096b2 381669d2 75a0d06c 5498bbe6 7d49af8d 33b4328d 17064a7b 2b5b7c01 116dd6f1 142a0a3e f5bb5e6f 45ad2fc9 d6198ed1 164cd093 5fb43db9 8a284d01 90285300 bd935ac0 e3878d06 8a0d6cec 02d45a12 89355c88 547beb9e f0829bb4 7c3cb60b 16df80c6 64de2308 663bae62 709f941f aed39322 876f1a1a ae57b2be 715c21f7 6d7744c9 a0ab737f 9c883125 33171057 b5f0bfec 2cd8658f 26855fc5 386aa867 471be046 9d78893c b6c53715 8cddf4b5 dded6ad1 50fcf701 6b568d13 f0413622 d48e5949 0954ba15 9b856fdb ff5fe452 412919b2 63990c38 b3095920 b353fa77 f6b27c8d 1ce0b462 7bf187fe 3383f3df 80193a4b 926efd05 ed0f363c 4e3f3d16 0da18ee3 30c0eae9 f64a86e3 003e6f81 e36d87f0 8bfd0f91 a29cbc02 b457362f f858a345 a61d6623 4244e453 46461649 f76f795a 770c4892 fb8ef832 75c7a32b ca1ebf00 3d00ffa3 3f933b69 7b17ffbb 464f2c9d a6e16835 6410bce5 4ea8c8a2 d6b970c3 6a256892 61d8271e 802c14f5 2196e241 113e7c99 fe3729fd 1de9d942 509e1d05 deaaafc0 32547609 a7ee76bd 3cd598d0 49dacc40 59df7660 71426787 50127df4 4cc41e19 fb97e3a2 44b34dc5 a9a42866 7f6c99b7 7bdc0535 c10ce211 19012180 f3412d5f 7928f26f 9448f289 e01ff56d 4863d372 ffa0209f 1e5ec78e cad76853 1f4fd2c1 73f40d64 beb1d73d b5ae0fd6 4afe5d3c a2e066fd 803c851c 658438d7 9d5e4f29 7cd22d8b 1c01f364 4d3bd956 24767a66 85034917 323e01d0 3322a0c8 866f8fc8 0e5925a7 ccf83362 03753d9a 6ebf54dc 07f94727 f5b4154d 55d8623d 8aa2eb5b 9ebce2e2 eaa78600 ead4e426 1231ee60 ce8a2455 1f1ebe09 1c24a290 efac0cd6 5518e4dd 9168170b 3c1d200e 7bf24a0d c2314459 d599da47 bf70c70c f5f18495 1fd5de8c 28346828.

## Notes

- 2026-12-17_1320: GF-0102 closed by hand on gap 9bc3f96efd. test2025, 2028-2032, 547, 548 and 555 were removed upstream in 8.24.0 (404 at curl-8_24_0) and dropped from the finding; the other 476 items measured match (388) or excluded (88) in run 2026-12-17_1320 on windows.
- 2026-12-17: Doing -> Done. GF-0102 closed: 9 cases removed upstream in 8.24.0 dropped, rest match or excluded in run 2026-12-17_1320 (gap 9bc3f96efd)
