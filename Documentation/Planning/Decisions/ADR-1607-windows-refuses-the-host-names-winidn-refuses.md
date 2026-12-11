# ADR-1607: Windows refuses the host names WinIDN refuses

Status: Accepted. Decided by Claude under Stewart's delegation.

## Context

STD-405 (BL-6635): on Windows, curl 8.23.0 (WinIDN, `IdnToAscii`) ends with exit 3 for a host with a disallowed character (U+2488, U+2024, U+180E, U+E0001), or with an empty label after mapping (`münchen..example`, `.münchen.example`, `a。.example`); Curl contacted the converted host. Measured with System32 curl.exe 8.23.0: also refused are U+2025, U+2026, U+249B, U+180F, U+2FF0 to U+2FFF, U+31EF, U+0378, private use, U+200E, U+2028, U+1680; accepted are the ignored characters (U+00AD, U+200B to U+200D, U+2060, variation selectors, U+FEFF), U+3000, U+00D7, `münchen.example.` (a trailing dot) and `a。b.example`.

## Decision

With the `transitional` flag of `CurlUrlHostNameMapping.Map` (true on Windows) a character WinIDN refuses becomes U+FFFD, which `CurlUrlHost` already refuses with exit 3, and an empty label but a trailing one is given U+FFFD too. The refused set is every code point UTS #46 marks disallowed (BL-6678: the 732 ranges of the Unicode 15.1.0 IdnaMappingTable.txt`disallowed` lines, CurlUrlHostNameDisallowedRanges), plus U+180F, which UTS #46 ignores and WinIDN refuses. Measured with System32 curl.exe 8.23.0: every sampled disallowed code point exits 3, including ones Unicode assigned after 15.1 (U+105C0, U+10D40), so the 15.1 table is the refused set. Managed rules, not a P/Invoke. Linux and macOS are unchanged.

## Consequences

`FitnessStd405Tests` pins both flag values and the host per platform with `[OSCondition]`; Linux-answer tests for `ü..example` are pinned to non-Windows. The earlier Unicode-category approximation is gone.
