---
id: GF-0127
title: On Windows, Curl's last stderr line on a command-line refusal says "try 'curl --help' or 'curl --manual'", where the System32 reference curl, built without the manual, says "try 'curl --help'"
area: behaviour
platform: windows
key: behaviour:try-help-line-names-manual-reference-build-lacks
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-11_1627
closed: 2026-12-11_1826
regression: false
items: [behaviour:test21, behaviour:test448, behaviour:test458, behaviour:test736, behaviour:test737]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests, Curl.Core.UnitLibrary, Curl.Core.UnitTests]
task:
tasks: []
---
# GF-0127 - On Windows, Curl's last stderr line on a command-line refusal says "try 'curl --help' or 'curl --manual'", where the System32 reference curl, built without the manual, says "try 'curl --help'"

## Summary

Curl differs from upstream curl in behaviour: On Windows, Curl's last stderr line on a command-line refusal says "try 'curl --help' or 'curl --manual'", where the System32 reference curl, built without the manual, says "try 'curl --help'".

## Evidence

All five: actual 'stderr differs', evidence 'was match; in-process and out-of-process differ'. Expected: test21, test448, test458 'reference curl exits 2; stdout 0 bytes'; test736, test737 'reference curl exits 37; stdout 0 bytes'. Rerun on 2026-12-11 against C:\Windows\System32\curl.exe 8.23.0 (CURL_GAP_REFERENCE_CURL) and tree/Hosts/Curl/Curl.Console/bin/Release/net10.0/curl.exe. Both exit with the same code and print the same lines up to the last one. Last line, reference: "curl: try 'curl --help' for more information". Last line, Curl: "curl: try 'curl --help' or 'curl --manual' for more information". test21 is `-I -d FOOO -F moo=moo localhost` (both exit 2 after the 'one HTTP request method' warning). The cross-check does not apply the cases' <setenv>, so in test448 and test458 both exit 2 on "Variable 'FUNVALUE' import fail, not set", and in test736 and test737 both exit 37 on 'IPFS automatic gateway detection failed'. `C:\Windows\System32\curl.exe -M` prints 'Warning: built-in manual was disabled at build-time'. Reproduce from the repository root: & C:\Windows\System32\curl.exe -I -d FOOO -F moo=moo localhost; & (Get-ChildItem Hosts/Curl/Curl.Console/bin/Release -Recurse -Filter curl.exe | Select-Object -First 1).FullName -I -d FOOO -F moo=moo localhost

## Suggestion

To match the Windows reference, Curl would print the hint without "or 'curl --manual'" on Windows, where the matched build has no built-in manual (upstream's helpf adds that half only under USE_MANUAL). The text is CommandLineRefusal.TryHelpLine in Curl.Cli.UnitLibrary, also used through IpfsGatewayFailure in Curl.Core.UnitLibrary; Linux and macOS keep the longer line. Explained by ADR-1623: for test428, the same difference, Curl keeps the longer text because Curl provides --manual and upstream and the Linux and macOS references expect it, and the case is excluded on Windows with decided:ADR-1623. Following that decision closes this group without a product change: add behaviour:test21, test448, test458, test736 and test737 for platform windows to Gap/Baselines/platform-exclusions.json, with an ADR-1623 amendment naming them.

## Measurements

- 2026-12-11_1627: 5 of 5 items are gaps.
- 2026-12-11_1826: 0 of 5 items are gaps.
- 2026-12-16_1923: 0 of 5 items are gaps.
- 2026-12-17_1320: 0 of 5 items are gaps.
- 2026-12-18_1134: 0 of 5 items are gaps.
- 2026-12-18_2049: 0 of 5 items are gaps.
- 2026-12-28_2044: 0 of 5 items are gaps.
- 2026-12-31_0906: 0 of 5 items are gaps.

## Log

- 2026-12-11_1627: Opened by gap-behaviour.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
