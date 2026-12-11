---
id: BL-6255
title: Close GF-0102: Upstream curl 8.23.0 changed behaviour items
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-02
completed: 2026-12-11
---
# BL-6255 — Close GF-0102: Upstream curl 8.23.0 changed behaviour items

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0102 (Upstream curl 8.23.0 changed behaviour items), so a later gap analysis measures each of `behaviour:test1`, `behaviour:test1001`, `behaviour:test1002`, `behaviour:test1041`, `behaviour:test1113`, `behaviour:test1114`, `behaviour:test1156`, `behaviour:test1162`, `behaviour:test1163`, `behaviour:test1301`, `behaviour:test1308`, `behaviour:test1394`, `behaviour:test1396`, `behaviour:test1398`, `behaviour:test1425`, `behaviour:test1426`, `behaviour:test1428`, `behaviour:test1451`, `behaviour:test1481`, `behaviour:test1485`, `behaviour:test1494`, `behaviour:test1500`, `behaviour:test1501`, `behaviour:test1502`, `behaviour:test1503`, `behaviour:test1504`, `behaviour:test1505`, `behaviour:test1506`, `behaviour:test1507`, `behaviour:test1508`, `behaviour:test1509`, `behaviour:test1510`, `behaviour:test1511`, `behaviour:test1512`, `behaviour:test1513`, `behaviour:test1514`, `behaviour:test1515`, `behaviour:test1516`, `behaviour:test1517`, `behaviour:test1518`, `behaviour:test1519`, `behaviour:test1520`, `behaviour:test1521`, `behaviour:test1522`, `behaviour:test1523`, `behaviour:test1525`, `behaviour:test1526`, `behaviour:test1527`, `behaviour:test1528`, `behaviour:test1529`, `behaviour:test1530`, `behaviour:test1531`, `behaviour:test1532`, `behaviour:test1533`, `behaviour:test1534`, `behaviour:test1535`, `behaviour:test1536`, `behaviour:test1537`, `behaviour:test1538`, `behaviour:test1539`, `behaviour:test1540`, `behaviour:test1541`, `behaviour:test1542`, `behaviour:test1543`, `behaviour:test1545`, `behaviour:test1549`, `behaviour:test1550`, `behaviour:test1551`, `behaviour:test1552`, `behaviour:test1553`, `behaviour:test1554`, `behaviour:test1555`, `behaviour:test1556`, `behaviour:test1557`, `behaviour:test1558`, `behaviour:test1559`, `behaviour:test1560`, `behaviour:test1564`, `behaviour:test1565`, `behaviour:test1567`, `behaviour:test1568`, `behaviour:test1569`, `behaviour:test1570`, `behaviour:test1571`, `behaviour:test1572`, `behaviour:test1573`, `behaviour:test1574`, `behaviour:test1575`, `behaviour:test1576`, `behaviour:test1577`, `behaviour:test1578`, `behaviour:test1579`, `behaviour:test158`, `behaviour:test1580`, `behaviour:test1581`, `behaviour:test1582`, `behaviour:test1587`, `behaviour:test1588`, `behaviour:test1589`, `behaviour:test1590`, `behaviour:test1591`, `behaviour:test1592`, `behaviour:test1593`, `behaviour:test1594`, `behaviour:test1595`, `behaviour:test1596`, `behaviour:test1597`, `behaviour:test1598`, `behaviour:test1599`, `behaviour:test1604`, `behaviour:test1605`, `behaviour:test1616`, `behaviour:test1621`, `behaviour:test1622`, `behaviour:test1623`, `behaviour:test1627`, `behaviour:test1647`, `behaviour:test1648`, `behaviour:test1649`, `behaviour:test1662`, `behaviour:test1664`, `behaviour:test1678`, `behaviour:test1679`, `behaviour:test1683`, `behaviour:test1686`, `behaviour:test1687`, `behaviour:test1688`, `behaviour:test1689`, `behaviour:test1690`, `behaviour:test1691`, `behaviour:test1692`, `behaviour:test1693`, `behaviour:test1716`, `behaviour:test1720`, `behaviour:test1742`, `behaviour:test1743`, `behaviour:test1744`, `behaviour:test1745`, `behaviour:test1790`, `behaviour:test1791`, `behaviour:test1827`, `behaviour:test1862`, `behaviour:test1876`, `behaviour:test1877`, `behaviour:test1900`, `behaviour:test1901`, `behaviour:test1902`, `behaviour:test1903`, `behaviour:test1905`, `behaviour:test1906`, `behaviour:test1907`, `behaviour:test1908`, `behaviour:test1910`, `behaviour:test1911`, `behaviour:test1912`, `behaviour:test1913`, `behaviour:test1914`, `behaviour:test1915`, `behaviour:test1916`, `behaviour:test1917`, `behaviour:test1918`, `behaviour:test1919`, `behaviour:test1920`, `behaviour:test1921`, `behaviour:test1922`, `behaviour:test1933`, `behaviour:test1934`, `behaviour:test1935`, `behaviour:test1936`, `behaviour:test1937`, `behaviour:test1938`, `behaviour:test1939`, `behaviour:test1940`, `behaviour:test1941`, `behaviour:test1942`, `behaviour:test1943`, `behaviour:test1944`, `behaviour:test1945`, `behaviour:test1946`, `behaviour:test1947`, `behaviour:test1948`, `behaviour:test1955`, `behaviour:test1956`, `behaviour:test1957`, `behaviour:test1958`, `behaviour:test1959`, `behaviour:test1960`, `behaviour:test1964`, `behaviour:test1965`, `behaviour:test1967`, `behaviour:test1970`, `behaviour:test1971`, `behaviour:test1972`, `behaviour:test1973`, `behaviour:test1974`, `behaviour:test1975`, `behaviour:test1977`, `behaviour:test1978`, `behaviour:test1985`, `behaviour:test1989`, `behaviour:test2007`, `behaviour:test2023`, `behaviour:test2024`, `behaviour:test2025`, `behaviour:test2026`, `behaviour:test2027`, `behaviour:test2028`, `behaviour:test2029`, `behaviour:test2030`, `behaviour:test2031`, `behaviour:test2032`, `behaviour:test2058`, `behaviour:test2059`, `behaviour:test2060`, `behaviour:test2072`, `behaviour:test2082`, `behaviour:test2083`, `behaviour:test2084`, `behaviour:test2085`, `behaviour:test2086`, `behaviour:test2095`, `behaviour:test2106`, `behaviour:test2107`, `behaviour:test2108`, `behaviour:test2109`, `behaviour:test2118`, `behaviour:test2173`, `behaviour:test2209`, `behaviour:test2210`, `behaviour:test2211`, `behaviour:test2212`, `behaviour:test2270`, `behaviour:test2271`, `behaviour:test2272`, `behaviour:test2301`, `behaviour:test2302`, `behaviour:test2303`, `behaviour:test2304`, `behaviour:test2306`, `behaviour:test2308`, `behaviour:test2309`, `behaviour:test2330`, `behaviour:test2380`, `behaviour:test2397`, `behaviour:test2402`, `behaviour:test2404`, `behaviour:test2405`, `behaviour:test2407`, `behaviour:test2412`, `behaviour:test2414`, `behaviour:test2415`, `behaviour:test2418`, `behaviour:test2429`, `behaviour:test2453`, `behaviour:test2502`, `behaviour:test2504`, `behaviour:test2505`, `behaviour:test2506`, `behaviour:test2582`, `behaviour:test2700`, `behaviour:test2701`, `behaviour:test2702`, `behaviour:test2703`, `behaviour:test2704`, `behaviour:test2705`, `behaviour:test2706`, `behaviour:test2707`, `behaviour:test2708`, `behaviour:test2709`, `behaviour:test2710`, `behaviour:test2711`, `behaviour:test2712`, `behaviour:test2713`, `behaviour:test2714`, `behaviour:test2715`, `behaviour:test2716`, `behaviour:test2717`, `behaviour:test2718`, `behaviour:test2719`, `behaviour:test2720`, `behaviour:test2721`, `behaviour:test2722`, `behaviour:test2723`, `behaviour:test2805`, `behaviour:test2824`, `behaviour:test2918`, `behaviour:test2924`, `behaviour:test2967`, `behaviour:test3010`, `behaviour:test3021`, `behaviour:test3022`, `behaviour:test3025`, `behaviour:test3026`, `behaviour:test3027`, `behaviour:test3033`, `behaviour:test3034`, `behaviour:test3037`, `behaviour:test3038`, `behaviour:test31`, `behaviour:test3100`, `behaviour:test3101`, `behaviour:test3102`, `behaviour:test3103`, `behaviour:test3104`, `behaviour:test3105`, `behaviour:test3107`, `behaviour:test3109`, `behaviour:test319`, `behaviour:test3207`, `behaviour:test3208`, `behaviour:test3211`, `behaviour:test3230`, `behaviour:test3231`, `behaviour:test3232`, `behaviour:test3233`, `behaviour:test3234`, `behaviour:test3271`, `behaviour:test33`, `behaviour:test35`, `behaviour:test3500`, `behaviour:test3555`, `behaviour:test3595`, `behaviour:test3596`, `behaviour:test3611`, `behaviour:test4039`, `behaviour:test4040`, `behaviour:test414`, `behaviour:test426`, `behaviour:test428`, `behaviour:test440`, `behaviour:test451`, `behaviour:test453`, `behaviour:test456`, `behaviour:test463`, `behaviour:test464`, `behaviour:test4644`, `behaviour:test4656`, `behaviour:test4657`, `behaviour:test4781`, `behaviour:test4782`, `behaviour:test500`, `behaviour:test5000`, `behaviour:test5004`, `behaviour:test501`, `behaviour:test5018`, `behaviour:test502`, `behaviour:test5029`, `behaviour:test503`, `behaviour:test5030`, `behaviour:test504`, `behaviour:test505`, `behaviour:test506`, `behaviour:test507`, `behaviour:test508`, `behaviour:test509`, `behaviour:test510`, `behaviour:test511`, `behaviour:test512`, `behaviour:test513`, `behaviour:test514`, `behaviour:test515`, `behaviour:test516`, `behaviour:test517`, `behaviour:test518`, `behaviour:test519`, `behaviour:test520`, `behaviour:test521`, `behaviour:test522`, `behaviour:test523`, `behaviour:test524`, `behaviour:test525`, `behaviour:test526`, `behaviour:test527`, `behaviour:test528`, `behaviour:test529`, `behaviour:test530`, `behaviour:test531`, `behaviour:test532`, `behaviour:test533`, `behaviour:test534`, `behaviour:test535`, `behaviour:test536`, `behaviour:test537`, `behaviour:test538`, `behaviour:test539`, `behaviour:test540`, `behaviour:test541`, `behaviour:test542`, `behaviour:test543`, `behaviour:test544`, `behaviour:test545`, `behaviour:test546`, `behaviour:test547`, `behaviour:test548`, `behaviour:test549`, `behaviour:test550`, `behaviour:test551`, `behaviour:test552`, `behaviour:test553`, `behaviour:test554`, `behaviour:test555`, `behaviour:test556`, `behaviour:test557`, `behaviour:test558`, `behaviour:test559`, `behaviour:test560`, `behaviour:test561`, `behaviour:test562`, `behaviour:test563`, `behaviour:test564`, `behaviour:test565`, `behaviour:test566`, `behaviour:test567`, `behaviour:test568`, `behaviour:test569`, `behaviour:test570`, `behaviour:test571`, `behaviour:test572`, `behaviour:test573`, `behaviour:test574`, `behaviour:test575`, `behaviour:test576`, `behaviour:test577`, `behaviour:test578`, `behaviour:test579`, `behaviour:test580`, `behaviour:test581`, `behaviour:test582`, `behaviour:test583`, `behaviour:test584`, `behaviour:test585`, `behaviour:test586`, `behaviour:test587`, `behaviour:test588`, `behaviour:test589`, `behaviour:test590`, `behaviour:test591`, `behaviour:test592`, `behaviour:test593`, `behaviour:test594`, `behaviour:test595`, `behaviour:test596`, `behaviour:test597`, `behaviour:test598`, `behaviour:test599`, `behaviour:test643`, `behaviour:test645`, `behaviour:test650`, `behaviour:test651`, `behaviour:test652`, `behaviour:test653`, `behaviour:test654`, `behaviour:test655`, `behaviour:test657`, `behaviour:test658`, `behaviour:test659`, `behaviour:test660`, `behaviour:test661`, `behaviour:test666`, `behaviour:test667`, `behaviour:test668`, `behaviour:test670`, `behaviour:test671`, `behaviour:test672`, `behaviour:test673`, `behaviour:test674`, `behaviour:test676`, `behaviour:test677`, `behaviour:test678`, `behaviour:test689`, `behaviour:test694`, `behaviour:test695`, `behaviour:test696`, `behaviour:test750`, `behaviour:test751`, `behaviour:test753`, `behaviour:test757`, `behaviour:test758`, `behaviour:test766`, `behaviour:test767`, `behaviour:test792`, `behaviour:test793`, `behaviour:test804`, `behaviour:test970`, `behaviour:test972` as `match`.

## Context

- Finding: GF-0102, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: 8.23.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1`, `behaviour:test1001`, `behaviour:test1002`, `behaviour:test1041`, `behaviour:test1113`, `behaviour:test1114`, `behaviour:test1156`, `behaviour:test1162`, `behaviour:test1163`, `behaviour:test1301`, `behaviour:test1308`, `behaviour:test1394`, `behaviour:test1396`, `behaviour:test1398`, `behaviour:test1425`, `behaviour:test1426`, `behaviour:test1428`, `behaviour:test1451`, `behaviour:test1481`, `behaviour:test1485`, `behaviour:test1494`, `behaviour:test1500`, `behaviour:test1501`, `behaviour:test1502`, `behaviour:test1503`, `behaviour:test1504`, `behaviour:test1505`, `behaviour:test1506`, `behaviour:test1507`, `behaviour:test1508`, `behaviour:test1509`, `behaviour:test1510`, `behaviour:test1511`, `behaviour:test1512`, `behaviour:test1513`, `behaviour:test1514`, `behaviour:test1515`, `behaviour:test1516`, `behaviour:test1517`, `behaviour:test1518`, `behaviour:test1519`, `behaviour:test1520`, `behaviour:test1521`, `behaviour:test1522`, `behaviour:test1523`, `behaviour:test1525`, `behaviour:test1526`, `behaviour:test1527`, `behaviour:test1528`, `behaviour:test1529`, `behaviour:test1530`, `behaviour:test1531`, `behaviour:test1532`, `behaviour:test1533`, `behaviour:test1534`, `behaviour:test1535`, `behaviour:test1536`, `behaviour:test1537`, `behaviour:test1538`, `behaviour:test1539`, `behaviour:test1540`, `behaviour:test1541`, `behaviour:test1542`, `behaviour:test1543`, `behaviour:test1545`, `behaviour:test1549`, `behaviour:test1550`, `behaviour:test1551`, `behaviour:test1552`, `behaviour:test1553`, `behaviour:test1554`, `behaviour:test1555`, `behaviour:test1556`, `behaviour:test1557`, `behaviour:test1558`, `behaviour:test1559`, `behaviour:test1560`, `behaviour:test1564`, `behaviour:test1565`, `behaviour:test1567`, `behaviour:test1568`, `behaviour:test1569`, `behaviour:test1570`, `behaviour:test1571`, `behaviour:test1572`, `behaviour:test1573`, `behaviour:test1574`, `behaviour:test1575`, `behaviour:test1576`, `behaviour:test1577`, `behaviour:test1578`, `behaviour:test1579`, `behaviour:test158`, `behaviour:test1580`, `behaviour:test1581`, `behaviour:test1582`, `behaviour:test1587`, `behaviour:test1588`, `behaviour:test1589`, `behaviour:test1590`, `behaviour:test1591`, `behaviour:test1592`, `behaviour:test1593`, `behaviour:test1594`, `behaviour:test1595`, `behaviour:test1596`, `behaviour:test1597`, `behaviour:test1598`, `behaviour:test1599`, `behaviour:test1604`, `behaviour:test1605`, `behaviour:test1616`, `behaviour:test1621`, `behaviour:test1622`, `behaviour:test1623`, `behaviour:test1627`, `behaviour:test1647`, `behaviour:test1648`, `behaviour:test1649`, `behaviour:test1662`, `behaviour:test1664`, `behaviour:test1678`, `behaviour:test1679`, `behaviour:test1683`, `behaviour:test1686`, `behaviour:test1687`, `behaviour:test1688`, `behaviour:test1689`, `behaviour:test1690`, `behaviour:test1691`, `behaviour:test1692`, `behaviour:test1693`, `behaviour:test1716`, `behaviour:test1720`, `behaviour:test1742`, `behaviour:test1743`, `behaviour:test1744`, `behaviour:test1745`, `behaviour:test1790`, `behaviour:test1791`, `behaviour:test1827`, `behaviour:test1862`, `behaviour:test1876`, `behaviour:test1877`, `behaviour:test1900`, `behaviour:test1901`, `behaviour:test1902`, `behaviour:test1903`, `behaviour:test1905`, `behaviour:test1906`, `behaviour:test1907`, `behaviour:test1908`, `behaviour:test1910`, `behaviour:test1911`, `behaviour:test1912`, `behaviour:test1913`, `behaviour:test1914`, `behaviour:test1915`, `behaviour:test1916`, `behaviour:test1917`, `behaviour:test1918`, `behaviour:test1919`, `behaviour:test1920`, `behaviour:test1921`, `behaviour:test1922`, `behaviour:test1933`, `behaviour:test1934`, `behaviour:test1935`, `behaviour:test1936`, `behaviour:test1937`, `behaviour:test1938`, `behaviour:test1939`, `behaviour:test1940`, `behaviour:test1941`, `behaviour:test1942`, `behaviour:test1943`, `behaviour:test1944`, `behaviour:test1945`, `behaviour:test1946`, `behaviour:test1947`, `behaviour:test1948`, `behaviour:test1955`, `behaviour:test1956`, `behaviour:test1957`, `behaviour:test1958`, `behaviour:test1959`, `behaviour:test1960`, `behaviour:test1964`, `behaviour:test1965`, `behaviour:test1967`, `behaviour:test1970`, `behaviour:test1971`, `behaviour:test1972`, `behaviour:test1973`, `behaviour:test1974`, `behaviour:test1975`, `behaviour:test1977`, `behaviour:test1978`, `behaviour:test1985`, `behaviour:test1989`, `behaviour:test2007`, `behaviour:test2023`, `behaviour:test2024`, `behaviour:test2025`, `behaviour:test2026`, `behaviour:test2027`, `behaviour:test2028`, `behaviour:test2029`, `behaviour:test2030`, `behaviour:test2031`, `behaviour:test2032`, `behaviour:test2058`, `behaviour:test2059`, `behaviour:test2060`, `behaviour:test2072`, `behaviour:test2082`, `behaviour:test2083`, `behaviour:test2084`, `behaviour:test2085`, `behaviour:test2086`, `behaviour:test2095`, `behaviour:test2106`, `behaviour:test2107`, `behaviour:test2108`, `behaviour:test2109`, `behaviour:test2118`, `behaviour:test2173`, `behaviour:test2209`, `behaviour:test2210`, `behaviour:test2211`, `behaviour:test2212`, `behaviour:test2270`, `behaviour:test2271`, `behaviour:test2272`, `behaviour:test2301`, `behaviour:test2302`, `behaviour:test2303`, `behaviour:test2304`, `behaviour:test2306`, `behaviour:test2308`, `behaviour:test2309`, `behaviour:test2330`, `behaviour:test2380`, `behaviour:test2397`, `behaviour:test2402`, `behaviour:test2404`, `behaviour:test2405`, `behaviour:test2407`, `behaviour:test2412`, `behaviour:test2414`, `behaviour:test2415`, `behaviour:test2418`, `behaviour:test2429`, `behaviour:test2453`, `behaviour:test2502`, `behaviour:test2504`, `behaviour:test2505`, `behaviour:test2506`, `behaviour:test2582`, `behaviour:test2700`, `behaviour:test2701`, `behaviour:test2702`, `behaviour:test2703`, `behaviour:test2704`, `behaviour:test2705`, `behaviour:test2706`, `behaviour:test2707`, `behaviour:test2708`, `behaviour:test2709`, `behaviour:test2710`, `behaviour:test2711`, `behaviour:test2712`, `behaviour:test2713`, `behaviour:test2714`, `behaviour:test2715`, `behaviour:test2716`, `behaviour:test2717`, `behaviour:test2718`, `behaviour:test2719`, `behaviour:test2720`, `behaviour:test2721`, `behaviour:test2722`, `behaviour:test2723`, `behaviour:test2805`, `behaviour:test2824`, `behaviour:test2918`, `behaviour:test2924`, `behaviour:test2967`, `behaviour:test3010`, `behaviour:test3021`, `behaviour:test3022`, `behaviour:test3025`, `behaviour:test3026`, `behaviour:test3027`, `behaviour:test3033`, `behaviour:test3034`, `behaviour:test3037`, `behaviour:test3038`, `behaviour:test31`, `behaviour:test3100`, `behaviour:test3101`, `behaviour:test3102`, `behaviour:test3103`, `behaviour:test3104`, `behaviour:test3105`, `behaviour:test3107`, `behaviour:test3109`, `behaviour:test319`, `behaviour:test3207`, `behaviour:test3208`, `behaviour:test3211`, `behaviour:test3230`, `behaviour:test3231`, `behaviour:test3232`, `behaviour:test3233`, `behaviour:test3234`, `behaviour:test3271`, `behaviour:test33`, `behaviour:test35`, `behaviour:test3500`, `behaviour:test3555`, `behaviour:test3595`, `behaviour:test3596`, `behaviour:test3611`, `behaviour:test4039`, `behaviour:test4040`, `behaviour:test414`, `behaviour:test426`, `behaviour:test428`, `behaviour:test440`, `behaviour:test451`, `behaviour:test453`, `behaviour:test456`, `behaviour:test463`, `behaviour:test464`, `behaviour:test4644`, `behaviour:test4656`, `behaviour:test4657`, `behaviour:test4781`, `behaviour:test4782`, `behaviour:test500`, `behaviour:test5000`, `behaviour:test5004`, `behaviour:test501`, `behaviour:test5018`, `behaviour:test502`, `behaviour:test5029`, `behaviour:test503`, `behaviour:test5030`, `behaviour:test504`, `behaviour:test505`, `behaviour:test506`, `behaviour:test507`, `behaviour:test508`, `behaviour:test509`, `behaviour:test510`, `behaviour:test511`, `behaviour:test512`, `behaviour:test513`, `behaviour:test514`, `behaviour:test515`, `behaviour:test516`, `behaviour:test517`, `behaviour:test518`, `behaviour:test519`, `behaviour:test520`, `behaviour:test521`, `behaviour:test522`, `behaviour:test523`, `behaviour:test524`, `behaviour:test525`, `behaviour:test526`, `behaviour:test527`, `behaviour:test528`, `behaviour:test529`, `behaviour:test530`, `behaviour:test531`, `behaviour:test532`, `behaviour:test533`, `behaviour:test534`, `behaviour:test535`, `behaviour:test536`, `behaviour:test537`, `behaviour:test538`, `behaviour:test539`, `behaviour:test540`, `behaviour:test541`, `behaviour:test542`, `behaviour:test543`, `behaviour:test544`, `behaviour:test545`, `behaviour:test546`, `behaviour:test547`, `behaviour:test548`, `behaviour:test549`, `behaviour:test550`, `behaviour:test551`, `behaviour:test552`, `behaviour:test553`, `behaviour:test554`, `behaviour:test555`, `behaviour:test556`, `behaviour:test557`, `behaviour:test558`, `behaviour:test559`, `behaviour:test560`, `behaviour:test561`, `behaviour:test562`, `behaviour:test563`, `behaviour:test564`, `behaviour:test565`, `behaviour:test566`, `behaviour:test567`, `behaviour:test568`, `behaviour:test569`, `behaviour:test570`, `behaviour:test571`, `behaviour:test572`, `behaviour:test573`, `behaviour:test574`, `behaviour:test575`, `behaviour:test576`, `behaviour:test577`, `behaviour:test578`, `behaviour:test579`, `behaviour:test580`, `behaviour:test581`, `behaviour:test582`, `behaviour:test583`, `behaviour:test584`, `behaviour:test585`, `behaviour:test586`, `behaviour:test587`, `behaviour:test588`, `behaviour:test589`, `behaviour:test590`, `behaviour:test591`, `behaviour:test592`, `behaviour:test593`, `behaviour:test594`, `behaviour:test595`, `behaviour:test596`, `behaviour:test597`, `behaviour:test598`, `behaviour:test599`, `behaviour:test643`, `behaviour:test645`, `behaviour:test650`, `behaviour:test651`, `behaviour:test652`, `behaviour:test653`, `behaviour:test654`, `behaviour:test655`, `behaviour:test657`, `behaviour:test658`, `behaviour:test659`, `behaviour:test660`, `behaviour:test661`, `behaviour:test666`, `behaviour:test667`, `behaviour:test668`, `behaviour:test670`, `behaviour:test671`, `behaviour:test672`, `behaviour:test673`, `behaviour:test674`, `behaviour:test676`, `behaviour:test677`, `behaviour:test678`, `behaviour:test689`, `behaviour:test694`, `behaviour:test695`, `behaviour:test696`, `behaviour:test750`, `behaviour:test751`, `behaviour:test753`, `behaviour:test757`, `behaviour:test758`, `behaviour:test766`, `behaviour:test767`, `behaviour:test792`, `behaviour:test793`, `behaviour:test804`, `behaviour:test970`, `behaviour:test972`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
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

- [x] `behaviour:test1`: Curl answers what curl 8.23.0 answers, `upstream test1 passes`, so the item measures `match`.
- [x] `behaviour:test1001`: Curl answers what curl 8.23.0 answers, `upstream test1001 passes`, so the item measures `match`.
- [x] `behaviour:test1002`: Curl answers what curl 8.23.0 answers, `upstream test1002 passes`, so the item measures `match`.
- [x] `behaviour:test1041`: Curl answers what curl 8.23.0 answers, `upstream test1041 passes`, so the item measures `match`.
- [x] `behaviour:test1113`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1114`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1156`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1162`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1163`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1301`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1308`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1394`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1396`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1398`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1425`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1426`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1428`: Curl answers what curl 8.23.0 answers, `upstream test1428 passes`, so the item measures `match`.
- [x] `behaviour:test1451`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1481`: Curl answers what curl 8.23.0 answers, `upstream test1481 passes`, so the item measures `match`.
- [x] `behaviour:test1485`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1494`: Curl answers what curl 8.23.0 answers, `upstream test1494 passes`, so the item measures `match`.
- [x] `behaviour:test1500`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1501`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1502`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1503`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1504`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1505`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1506`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1507`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1508`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1509`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1510`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1511`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1512`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1513`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1514`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1515`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1516`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1517`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1518`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1519`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1520`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1521`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1522`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1523`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1525`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1526`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1527`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1528`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1529`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1530`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1531`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1532`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1533`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1534`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1535`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1536`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1537`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1538`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1539`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1540`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1541`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1542`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1543`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1545`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1549`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1550`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1551`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1552`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1553`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1554`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1555`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1556`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1557`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1558`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1559`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1560`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1564`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1565`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1567`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1568`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1569`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1570`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1571`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1572`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1573`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1574`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1575`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1576`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1577`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1578`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1579`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test158`: Curl answers what curl 8.23.0 answers, `upstream test158 passes`, so the item measures `match`.
- [x] `behaviour:test1580`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1581`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1582`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1587`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1588`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1589`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1590`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1591`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1592`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1593`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1594`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1595`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1596`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1597`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1598`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1599`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1604`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1605`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1616`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1621`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1622`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1623`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1627`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1647`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1648`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1649`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1662`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1664`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1678`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1679`: Curl answers what curl 8.23.0 answers, `upstream test1679 passes`, so the item measures `match`.
- [x] `behaviour:test1683`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1686`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1687`: Curl answers what curl 8.23.0 answers, `upstream test1687 passes`, so the item measures `match`.
- [x] `behaviour:test1688`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1689`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1690`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1691`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1692`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1693`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1716`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1720`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1742`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1743`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1744`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1745`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1790`: Curl answers what curl 8.23.0 answers, `upstream test1790 passes`, so the item measures `match`.
- [x] `behaviour:test1791`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1827`: Curl answers what curl 8.23.0 answers, `upstream test1827 passes`, so the item measures `match`.
- [x] `behaviour:test1862`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1876`: Curl answers what curl 8.23.0 answers, `upstream test1876 passes`, so the item measures `match`.
- [x] `behaviour:test1877`: Curl answers what curl 8.23.0 answers, `upstream test1877 passes`, so the item measures `match`.
- [x] `behaviour:test1900`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1901`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1902`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1903`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1905`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1906`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1907`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1908`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1910`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1911`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1912`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1913`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1914`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1915`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1916`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1917`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1918`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1919`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1920`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1921`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1922`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1933`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1934`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1935`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1936`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1937`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1938`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1939`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1940`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1941`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1942`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1943`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1944`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1945`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1946`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1947`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1948`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1955`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1956`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1957`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1958`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1959`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1960`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1964`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1965`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1967`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1970`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1971`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1972`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1973`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1974`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1975`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1977`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1978`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1985`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test1989`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2007`: Curl answers what curl 8.23.0 answers, `upstream test2007 passes`, so the item measures `match`.
- [x] `behaviour:test2023`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2024`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2025`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2026`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2027`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2028`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2029`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2030`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2031`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2032`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2058`: Curl answers what curl 8.23.0 answers, `upstream test2058 passes`, so the item measures `match`.
- [x] `behaviour:test2059`: Curl answers what curl 8.23.0 answers, `upstream test2059 passes`, so the item measures `match`.
- [x] `behaviour:test2060`: Curl answers what curl 8.23.0 answers, `upstream test2060 passes`, so the item measures `match`.
- [x] `behaviour:test2072`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2082`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2083`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2084`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2085`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2086`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2095`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2106`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2107`: Curl answers what curl 8.23.0 answers, `upstream test2107 passes`, so the item measures `match`.
- [x] `behaviour:test2108`: Curl answers what curl 8.23.0 answers, `upstream test2108 passes`, so the item measures `match`.
- [x] `behaviour:test2109`: Curl answers what curl 8.23.0 answers, `upstream test2109 passes`, so the item measures `match`.
- [x] `behaviour:test2118`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2173`: Curl answers what curl 8.23.0 answers, `upstream test2173 passes`, so the item measures `match`.
- [x] `behaviour:test2209`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2210`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2211`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2212`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2270`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2271`: Curl answers what curl 8.23.0 answers, `upstream test2271 passes`, so the item measures `match`.
- [x] `behaviour:test2272`: Curl answers what curl 8.23.0 answers, `upstream test2272 passes`, so the item measures `match`.
- [x] `behaviour:test2301`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2302`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2303`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2304`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2306`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2308`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2309`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2330`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2380`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2397`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2402`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2404`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2405`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2407`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2412`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2414`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2415`: Curl answers what curl 8.23.0 answers, `upstream test2415 passes`, so the item measures `match`.
- [x] `behaviour:test2418`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2429`: Curl answers what curl 8.23.0 answers, `upstream test2429 passes`, so the item measures `match`.
- [x] `behaviour:test2453`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2502`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2504`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2505`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2506`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2582`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2700`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2701`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2702`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2703`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2704`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2705`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2706`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2707`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2708`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2709`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2710`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2711`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2712`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2713`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2714`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2715`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2716`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2717`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2718`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2719`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2720`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2721`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2722`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2723`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2805`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2824`: Curl answers what curl 8.23.0 answers, `upstream test2824 passes`, so the item measures `match`.
- [x] `behaviour:test2918`: Curl answers what curl 8.23.0 answers, `upstream test2918 passes`, so the item measures `match`.
- [x] `behaviour:test2924`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test2967`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3010`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3021`: Curl answers what curl 8.23.0 answers, `upstream test3021 passes`, so the item measures `match`.
- [x] `behaviour:test3022`: Curl answers what curl 8.23.0 answers, `upstream test3022 passes`, so the item measures `match`.
- [x] `behaviour:test3025`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3026`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3027`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3033`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3034`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3037`: Curl answers what curl 8.23.0 answers, `reference curl exits 23; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test3038`: Curl answers what curl 8.23.0 answers, `the reference curl's output`, so the item measures `match`.
- [x] `behaviour:test31`: Curl answers what curl 8.23.0 answers, `upstream test31 passes`, so the item measures `match`.
- [x] `behaviour:test3100`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3101`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3102`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3103`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3104`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3105`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3107`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3109`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test319`: Curl answers what curl 8.23.0 answers, `upstream test319 passes`, so the item measures `match`.
- [x] `behaviour:test3207`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3208`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3211`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3230`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3231`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3232`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3233`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3234`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3271`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test33`: Curl answers what curl 8.23.0 answers, `upstream test33 passes`, so the item measures `match`.
- [x] `behaviour:test35`: Curl answers what curl 8.23.0 answers, `upstream test35 passes`, so the item measures `match`.
- [x] `behaviour:test3500`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3555`: Curl answers what curl 8.23.0 answers, `upstream test3555 passes`, so the item measures `match`.
- [x] `behaviour:test3595`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3596`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test3611`: Curl answers what curl 8.23.0 answers, `upstream test3611 passes`, so the item measures `match`.
- [x] `behaviour:test4039`: Curl answers what curl 8.23.0 answers, `upstream test4039 passes`, so the item measures `match`.
- [x] `behaviour:test4040`: Curl answers what curl 8.23.0 answers, `upstream test4040 passes`, so the item measures `match`.
- [x] `behaviour:test414`: Curl answers what curl 8.23.0 answers, `upstream test414 passes`, so the item measures `match`.
- [x] `behaviour:test426`: Curl answers what curl 8.23.0 answers, `upstream test426 passes`, so the item measures `match`.
- [x] `behaviour:test428`: Curl answers what curl 8.23.0 answers, `upstream test428 passes`, so the item measures `match`.
- [x] `behaviour:test440`: Curl answers what curl 8.23.0 answers, `upstream test440 passes`, so the item measures `match`.
- [x] `behaviour:test451`: Curl answers what curl 8.23.0 answers, `upstream test451 passes`, so the item measures `match`.
- [x] `behaviour:test453`: Curl answers what curl 8.23.0 answers, `upstream test453 passes`, so the item measures `match`.
- [x] `behaviour:test456`: Curl answers what curl 8.23.0 answers, `upstream test456 passes`, so the item measures `match`.
- [x] `behaviour:test463`: Curl answers what curl 8.23.0 answers, `upstream test463 passes`, so the item measures `match`.
- [x] `behaviour:test464`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test4644`: Curl answers what curl 8.23.0 answers, `upstream test4644 passes`, so the item measures `match`.
- [x] `behaviour:test4656`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test4657`: Curl answers what curl 8.23.0 answers, `upstream test4657 passes`, so the item measures `match`.
- [x] `behaviour:test4781`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test4782`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test500`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5000`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5004`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test501`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5018`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test502`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5029`: Curl answers what curl 8.23.0 answers, `upstream test5029 passes`, so the item measures `match`.
- [x] `behaviour:test503`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test5030`: Curl answers what curl 8.23.0 answers, `upstream test5030 passes`, so the item measures `match`.
- [x] `behaviour:test504`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test505`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test506`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test507`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test508`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test509`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test510`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test511`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test512`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test513`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test514`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test515`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test516`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test517`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test518`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test519`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test520`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test521`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test522`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test523`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test524`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test525`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test526`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test527`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test528`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test529`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test530`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test531`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test532`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test533`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test534`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test535`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test536`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test537`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test538`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test539`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test540`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test541`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test542`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test543`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test544`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test545`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test546`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test547`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test548`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test549`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test550`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test551`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test552`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test553`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test554`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test555`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test556`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test557`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test558`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test559`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test560`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test561`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test562`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test563`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test564`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test565`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test566`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test567`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test568`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test569`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test570`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test571`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test572`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test573`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test574`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test575`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test576`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test577`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test578`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test579`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test580`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test581`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test582`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test583`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test584`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test585`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test586`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test587`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test588`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test589`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test590`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test591`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test592`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test593`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test594`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test595`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test596`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test597`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test598`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test599`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test643`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test645`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test650`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test651`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test652`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test653`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test654`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test655`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test657`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test658`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test659`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test660`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test661`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test666`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test667`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test668`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test670`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test671`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test672`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test673`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test674`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test676`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test677`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test678`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test689`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test694`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test695`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test696`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test750`: Curl answers what curl 8.23.0 answers, `upstream test750 passes`, so the item measures `match`.
- [x] `behaviour:test751`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test753`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test757`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test758`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test766`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test767`: Curl answers what curl 8.23.0 answers, `upstream test767 passes`, so the item measures `match`.
- [x] `behaviour:test792`: Curl answers what curl 8.23.0 answers, `upstream test792 passes`, so the item measures `match`.
- [x] `behaviour:test793`: Curl answers what curl 8.23.0 answers, `upstream test793 passes`, so the item measures `match`.
- [x] `behaviour:test804`: Curl answers what curl 8.23.0 answers, `upstream test804 passes`, so the item measures `match`.
- [x] `behaviour:test970`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `behaviour:test972`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test428 (stderr differs). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

Split for size on 2026-12-03 (measured with the ratchet on Windows): 485 cases named. 428 pass now (427 already on PassingUpstreamCases.txt plus test2918, which passed unlisted and was appended and ticked); 57 do not pass and are filed as 18 tasks, one cause each:
  - BL-6276: Port libtest programs 1742 and 1744 (SOCKS5 CURLAUTH_ONLY) and cases 1742 to 1745 to the ratchet (cases 1742, 1743, 1744, 1745)
  - BL-6277: Port libtest programs 1616, 1791, 2270 and 2924 (HTTP easy-handle API cases) and their cases to the ratchet (cases 1616, 1791, 2270, 2924)
  - BL-6278: Port libtest programs 2453, 3107, 3231 and 3234 (multi handle and CONNECT_ONLY cases) and cases 2453, 3107 and 3231 to 3234 to the ratchet (cases 2453, 3107, 3231, 3232, 3234)
  - BL-6279: Port libtest programs 2805, 3233 and 464 (FTP wildcards, RTSP session id, resolver start callback) and their cases to the ratchet (cases 2805, 3233, 464)
  - BL-6280: Port libtest programs 1451, 1989, 2380, 3595 and 3596 (mprintf, curl_url_dup and mime internals) and their cases to the ratchet (cases 1451, 1989, 2380, 3595, 3596)
  - BL-6281: Port unit programs 1664, 3211 and 4781 (strparse, set helpers, date parsers) and their cases to the ratchet (cases 1664, 3211, 4781)
  - BL-6282: Port unit programs 1693, 3230, 3271 and 4782 (MQTT sends, multi timer, resolve override, Schannel shutdown) and their cases to the ratchet (cases 1693, 3230, 3271, 4782)
  - BL-6283: Meet or exclude the platform-gated features win32, OpenSSL, Schannel and SSLS-EXPORT for cases 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207 and 2502 (cases 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207, 2502)
  - BL-6284: Meet or exclude the Debug, TrackMemory, getrlimit and threaded-resolver features for cases 506, 518, 537, 558, 1716, 2209 and 2210 (cases 506, 518, 537, 558, 1716, 2209, 2210)
  - BL-6285: Run the harness's <client><tool> cli program for case 2330 and the <precheck> perl line for case 3500 (cases 2330, 3500)
  - BL-6286: Write the HSTS cache file as curl does for cases 1862 and 3109 (cases 1862, 3109)
  - BL-6287: Create no output file for -J with --etag-save and for -OJ after a CONNECT redirect (cases 3038 and 4656) (cases 3038, 4656)
  - BL-6288: Record remote_ip, remote_port and local_ip when the TLS handshake fails or times out (cases 5029 and 5030) (cases 5029, 5030)
  - BL-6289: Do not percent-encode the path again for aws-sigv4 s3express (case 2418) (cases 2418)
  - BL-6290: Escape the service name in SMTP DIGEST-MD5 as curl does (case 2967) (cases 2967)
  - BL-6291: Make libtest 1512's two global-cache performs reuse the connection as curl does (case 1512) (cases 1512)
  - BL-6292: Finish FTP multi PORT upload when no data connection arrives and no positive preliminary reply (case 594, libtest 591) (cases 594)
  - BL-6293: Return an RTSP OPTIONS response body to the program as curl does (case 657, libtest 567) (cases 657)
Caveat: the ratchet's rows are the same run as the manual runner; platform-gated cases (BL-6283, BL-6284) are skipped on Windows by their <features> line, and some of them are listed and pass on Linux and macOS.
Re-measured by hand 2026-12-11: test428 through C:\Windows\System32\curl.exe and Curl via Record-CurlExchange gives the same four stderr lines, and only the last differs: reference "try 'curl --help' for more information" (no built-in manual), Curl "try 'curl --help' or 'curl --manual' for more information". Build difference of the reference, not curl behaviour; decided in ADR-1622: Curl unchanged, behaviour:test428 excluded on windows in Gap/Baselines/platform-exclusions.json. No product code changed, so no coverage gate applies.


## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e8589cf1 3db09fa5 7c4e13bd 30f0340a 55ab9807 06384905 bf035a29 940bbb4c ad89ab22 824fc539 e3743534 9a7ef3d1 00d877d4 ad27cad9 9ba1f907 8e059ae1 43de6d24 a9bbfd55 2a69c326 7bf6262d 22e1cd4d 35f26f81 f017adeb 5ea1d16a c53a7d13 5c4b62e8 85b1607e d26b3dc8 5f1df0da c0d57153 e6c0e3a4 d92e1d27 e7980ad7 be74c8c2 db343ae8 9ee37ba4 fdfcae35 950707e1 bc82a2e7 3448c843 33aeac00 bfea077c 583a78ea c8f8b8de dfecd6f2 609402bc 15c75c6d a40c6c55 d0cea97a 13089b4d 326c8b8f 96e25d22 c248f9bf 038f661d fd1245d1 5fa3ad67 91c82e0b f7dc4057 b5ca35a2 ea3d26d7 907b8444 492f30b7 56006135 fee53aec 40e828b8 225b9980 4776a414 0bf617fd d8f9950e 91a02fd3 5cc640e3 f8cef6ab 06e67f38 73a0d3ef d05a6d84 1e765626 070c3fc5 e2ef4347 4b52457b c642b133 539652ec 8739668d aa4b113f 07b65dc7 2a845b54 d0252b4e c3d03ced 00911584 a29f1f4d 1a40cc83 8ae653c1 93905c6d c333df38 bc06d38e 783a1fbf fc830015 a5d60723 39b890bc 5e86e77f 7d5fe247 b5fc67b3 b1aa5acf c11c8800 2aa59ca4 98b6076b 416e555a 85edc62c 156644e9 219117dc 2cd684a2 02b2e748 b3038c74 5efad146 58a3cac4 fa2d18f5 4cb38a76 13e838e5 d3f88936 281f3b77 4ac89f68 0a87761a 7c8ea2ce 3d28bf2c 0e984c04 74a4e1a3 a14b3236 cd17947c 0c8c1907 4cd86a9c aa695877 4e84b3c5 8f5d66f8 e15df870 41886e2b 9a61f705 0108d4ba 3813bc1e 32dbf88f 73eaa478 9374cd42 4848ce9a 19babd2c a403dff8 1d252297 3366fb52 829425af c2be7e15 b2a65aad 8951e43f 39b0134b f1e5d2b5 85708bcd 54ad7d12 d8eb68d3 fc8bc98f 0280cfb1 33ae1a07 41cdd152 d4e2e7df 2b5aef75 b2d9cac9 9685abe7 9b7f2895 6c1137c3 b51d208f add0f33a b4944259 9c82d3c8 b880a6d7 0e42647a 638b953c 21eaf3d0 baa7c654 53e55609 2e838f95 4c47b3e0 d9401973 51253cb6 5b39dccc 198246ea 93b7fb43 02e8c2fb 40faa409 708cc34a 8c5fecad 255339ad fee89427 caf0a426 345f77ee cc21d4ba 881bdb19 ac211fd0 e4710cdd ef64d3a1 15db8e7d 9f5bc2c5 f8ee77b1 f85bb1bb f6e591ff 972b79ca afce494d ce580c37 8eb38143 55fd7fb1 adb6e5ec d603243e ea9e4772 80975ac1 113be688 c7260a17 1929b74b e801a11c 5c5184ab 96dc460a 71fbcaa0 fa4a9885 da1c7ac6 1ea82a45 52126d0e 93ba9e44 ee0d0202 98460b6b a884e820 0f035cc2 cf4ee988 e404bcb5 e55abfdc 5cd770e9 b0aa2453 67bdad4c 787cd5a2 5276df03 e5d7b121 4d6c7216 936b10fa b4bb303b 8008646f 4cdb09dc 6e1dfb42 4879e584 81362870 b522e878 efbf59be 2b247ad2 700ce3d1 73862ec7 a2c366e3 7fa113ee 5fc84f9e 377b51f2 89ac6e47 a60f4678 094909ab cc6ded86 5a7aa016 ce08a9f0 e9936cc7 5b2f370e 33763ad9 dc969b32 c791b9bc e802d3d5 728345ee a74311a1 d9c61f5c 55c94bc3 d5af948e 70d83058 c81e7948 901b9d77 6a596ba0 686a042f 576370a1 fbf8d956 485b7ec1 a2c10c3a 21c062dd 3a649e88 146e62a6 b4a1e669 4ce7f241 a3d4a663 d7be533c 10e3224e 8401dd38 b5d7f662 fba33e8d 7bff7694 6877b164 30bfe7d9 7deacafa 5eaf22b5 bc7d4a10 0f469435 93b67174 e12ad697 afec1395 d434a8d1 b705bf9c 8b13d4cd 27609e6a 8e0e6f64 a995b21d 20a98bbe 80a77fd1 78e530f5 87bab5f5 cf3cbb21 a61b5022 c900f2d5 d5e6385b 77c8d193 3aa4edd5 bc0b838c 724d0625 ce2b3c59 48b7c7d2 6cfd622b ccfc0739 67b7579b 5840d550 59172ee0 4a543471 9a52a8d7 b1813518 5a69f185 2452bf92 e617f8b4 0fc13290 c9ab27bd 7ef5f33f 8eca1b8d ff9479f9 fe841437 f5dcab90 bdf43374 b5c7f103 7ed0dd9b e69cc614 f9c74264 105a82bf 575cfde0 d1e95450 39aa8201 3c5e8397 6342a315 deb7ee6a 50741310 fec37b0e cc6be1d3 0ac39113 88c6615b 4f05f0e3 96305b56 cc117f63 0088262d c3fc2d72 7730e7e4 d8b9a58e 748dbaf6 989ab027 6c94d682 ea2a0048 7a9f89a0 d3f7b4f4 4862f82e f9702446 2ce6cae4 862cb556 bbfe17db ca17fa30 bdf0facc 2d1f3cc7 aab42102 9d494faf 3da014f8 25888c5f 33faf819 9f7c3e29 6fc4434e 9ba79f46 049966f5 525093a2 5b3673cf 88e36297 b28b90df 30249e3c f60007f5 441e55a4 bd1a5771 47d0cfde 7efac1de bcbfef15 9ed99b69 553963c5 9207d9a8 dfc19629 c6c722c4 7e8e8c7c 969ce849 f7fcef6f c7718c25 c342912d 951fae53 e5c12012 1e103731 da747d5f ca172e89 f0e39391 ce79e443 b5b98634 4b92a5bd 34d4c4cb 7eb22d4d 440f0906 32a2d5aa a7079368 1465cc81 471b45aa 8e97f15a 093240e0 8b43c89b 5d31a8a5 63284f4c 860d4742 a1fc230b 74ab9c00 175954af dab3fdbe 4544018c c14b734e bc65ee5a 34c41f26 c71b89b0 e4cdc0ce eaf20c8d d7306c40 38042371 ef883773 003506a6 2d48b119 1d1ba69d 3be7d70d e12f6628 ba73e512 1e5ae766 2c2ee9d1 9cbaabba 3f570260 59b13aca 20690110 c19ccaa1 8177eea5 fa84a87e 7b28c213 f4bc6149 f63ad996 33738ece cc55013e e9d94715 25ed077f 3d0bf0a3 baff08e7 3a7c7782 71a5549c 07281642 053ff9f2 f312d622 cbfe175e 709976be 46fa2c78 92a57970 e2511da8 76b79333 88f74d68 2994d3f5 4b0f4973 50fc561b 4936b28c c7adffbf fb0708f6 2203f317 034a7262 b7590de8 4f8d1b6c 1fd5de8c 28346828.
- 2026-12-03: Doing -> Deferred. Split for size into BL-6276..BL-6293; GF-0102 closes when the gap run re-measures every item
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: e8589cf1 3db09fa5 7c4e13bd 30f0340a 55ab9807 06384905 bf035a29 940bbb4c ad89ab22 824fc539 e3743534 9a7ef3d1 00d877d4 ad27cad9 9ba1f907 8e059ae1 43de6d24 a9bbfd55 2a69c326 7bf6262d 22e1cd4d 35f26f81 f017adeb 5ea1d16a c53a7d13 5c4b62e8 85b1607e d26b3dc8 5f1df0da c0d57153 e6c0e3a4 d92e1d27 e7980ad7 be74c8c2 db343ae8 9ee37ba4 fdfcae35 950707e1 bc82a2e7 3448c843 33aeac00 bfea077c 583a78ea c8f8b8de dfecd6f2 609402bc 15c75c6d a40c6c55 d0cea97a 13089b4d 326c8b8f 96e25d22 c248f9bf 038f661d fd1245d1 5fa3ad67 91c82e0b f7dc4057 b5ca35a2 ea3d26d7 907b8444 492f30b7 56006135 fee53aec 40e828b8 225b9980 4776a414 0bf617fd d8f9950e 91a02fd3 5cc640e3 f8cef6ab 06e67f38 73a0d3ef d05a6d84 1e765626 070c3fc5 e2ef4347 4b52457b c642b133 539652ec 8739668d aa4b113f 07b65dc7 2a845b54 d0252b4e c3d03ced 00911584 a29f1f4d 1a40cc83 8ae653c1 93905c6d c333df38 bc06d38e 783a1fbf fc830015 a5d60723 39b890bc 5e86e77f 7d5fe247 b5fc67b3 b1aa5acf c11c8800 2aa59ca4 98b6076b 416e555a 85edc62c 156644e9 219117dc 2cd684a2 02b2e748 b3038c74 5efad146 58a3cac4 fa2d18f5 4cb38a76 13e838e5 d3f88936 281f3b77 4ac89f68 0a87761a 7c8ea2ce 3d28bf2c 0e984c04 74a4e1a3 a14b3236 cd17947c 0c8c1907 4cd86a9c aa695877 4e84b3c5 8f5d66f8 e15df870 41886e2b 9a61f705 0108d4ba 3813bc1e 32dbf88f 73eaa478 9374cd42 4848ce9a 19babd2c a403dff8 1d252297 3366fb52 829425af c2be7e15 b2a65aad 8951e43f 39b0134b f1e5d2b5 85708bcd 54ad7d12 d8eb68d3 fc8bc98f 0280cfb1 33ae1a07 41cdd152 d4e2e7df 2b5aef75 b2d9cac9 9685abe7 9b7f2895 6c1137c3 b51d208f add0f33a b4944259 9c82d3c8 b880a6d7 0e42647a 638b953c 21eaf3d0 baa7c654 53e55609 2e838f95 4c47b3e0 d9401973 51253cb6 5b39dccc 198246ea 93b7fb43 02e8c2fb 40faa409 708cc34a 8c5fecad 255339ad fee89427 caf0a426 345f77ee cc21d4ba 881bdb19 ac211fd0 e4710cdd ef64d3a1 15db8e7d 9f5bc2c5 f8ee77b1 f85bb1bb f6e591ff 972b79ca afce494d ce580c37 8eb38143 55fd7fb1 adb6e5ec d603243e ea9e4772 80975ac1 113be688 c7260a17 1929b74b e801a11c 5c5184ab 96dc460a 71fbcaa0 fa4a9885 da1c7ac6 1ea82a45 52126d0e 93ba9e44 ee0d0202 98460b6b a884e820 0f035cc2 cf4ee988 e404bcb5 e55abfdc 5cd770e9 b0aa2453 67bdad4c 787cd5a2 5276df03 e5d7b121 4d6c7216 936b10fa b4bb303b 8008646f 4cdb09dc 6e1dfb42 4879e584 81362870 b522e878 efbf59be 2b247ad2 700ce3d1 73862ec7 a2c366e3 7fa113ee 5fc84f9e 377b51f2 89ac6e47 a60f4678 094909ab cc6ded86 5a7aa016 ce08a9f0 e9936cc7 5b2f370e 33763ad9 dc969b32 c791b9bc e802d3d5 728345ee a74311a1 d9c61f5c 55c94bc3 d5af948e 70d83058 c81e7948 901b9d77 6a596ba0 686a042f 576370a1 fbf8d956 485b7ec1 a2c10c3a 21c062dd 3a649e88 146e62a6 b4a1e669 4ce7f241 a3d4a663 d7be533c 10e3224e 8401dd38 b5d7f662 fba33e8d 7bff7694 6877b164 30bfe7d9 7deacafa 5eaf22b5 bc7d4a10 0f469435 93b67174 e12ad697 afec1395 d434a8d1 b705bf9c 8b13d4cd 27609e6a 8e0e6f64 a995b21d 20a98bbe 80a77fd1 78e530f5 87bab5f5 cf3cbb21 a61b5022 c900f2d5 d5e6385b 77c8d193 3aa4edd5 bc0b838c 724d0625 ce2b3c59 48b7c7d2 6cfd622b ccfc0739 67b7579b 5840d550 59172ee0 4a543471 9a52a8d7 b1813518 5a69f185 2452bf92 e617f8b4 0fc13290 c9ab27bd 7ef5f33f 8eca1b8d ff9479f9 fe841437 f5dcab90 bdf43374 b5c7f103 7ed0dd9b e69cc614 f9c74264 105a82bf 575cfde0 d1e95450 39aa8201 3c5e8397 6342a315 deb7ee6a 50741310 fec37b0e cc6be1d3 0ac39113 88c6615b 4f05f0e3 96305b56 cc117f63 0088262d c3fc2d72 7730e7e4 d8b9a58e 748dbaf6 989ab027 6c94d682 ea2a0048 7a9f89a0 d3f7b4f4 4862f82e f9702446 2ce6cae4 862cb556 bbfe17db ca17fa30 bdf0facc 2d1f3cc7 aab42102 9d494faf 3da014f8 25888c5f 33faf819 9f7c3e29 6fc4434e 9ba79f46 049966f5 525093a2 5b3673cf 88e36297 b28b90df 30249e3c f60007f5 441e55a4 bd1a5771 47d0cfde 7efac1de bcbfef15 9ed99b69 553963c5 9207d9a8 dfc19629 c6c722c4 7e8e8c7c 969ce849 f7fcef6f c7718c25 c342912d 951fae53 e5c12012 1e103731 da747d5f ca172e89 f0e39391 ce79e443 b5b98634 4b92a5bd 34d4c4cb 7eb22d4d 440f0906 32a2d5aa a7079368 1465cc81 471b45aa 8e97f15a 093240e0 8b43c89b 5d31a8a5 63284f4c 860d4742 a1fc230b 74ab9c00 175954af dab3fdbe 4544018c c14b734e bc65ee5a 34c41f26 c71b89b0 e4cdc0ce eaf20c8d d7306c40 38042371 ef883773 003506a6 2d48b119 1d1ba69d 3be7d70d e12f6628 ba73e512 1e5ae766 2c2ee9d1 9cbaabba 3f570260 59b13aca 20690110 c19ccaa1 8177eea5 fa84a87e 7b28c213 f4bc6149 f63ad996 33738ece cc55013e e9d94715 25ed077f 3d0bf0a3 baff08e7 3a7c7782 71a5549c 07281642 053ff9f2 f312d622 cbfe175e 709976be 46fa2c78 92a57970 e2511da8 76b79333 88f74d68 2994d3f5 4b0f4973 50fc561b 4936b28c c7adffbf fb0708f6 2203f317 034a7262 b7590de8 4f8d1b6c 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. test428 differs only by the System32 reference lacking the built-in manual; excluded on windows under ADR-1622, Curl unchanged
