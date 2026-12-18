---
id: BL-6747
title: Re-vendor the upstream test data at curl-8_24_0
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6741, BL-6742, BL-6743, BL-6745]
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary, Conformance/Harness/Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6747 — Re-vendor the upstream test data at curl-8_24_0


## Goal

The vendored upstream test data is upstream curl's `tests/data` at `curl-8_24_0`, and the
upstream-case ratchet passes against it.

## Context

ADR-1641 step 3. Repeats BL-6191 one version on; read its Notes first (`Tasks/Done/2026-12-03/`).
Run `Update-UpstreamTestData.ps1 -Tag curl-8_24_0` in
`Conformance/Harness/Curl.Conformance.UnitTests/CurlTestCases/Original`.

Comparing the tarballs: 54 cases are removed (51 NTLM cases, and the unit tests 1611, 1612 and 1615 of
the removed MD4, HMAC and SHA-512/256 code), and 2,010 change. All but 504 of those only lose
comment lines such as `# Server-side`, so expect a large diff with few changed expectations.

`PassingUpstreamCases.txt` is a ratchet:

- A removed case leaves the list.
- A changed case that now fails leaves the list only with a `Fix` task filed for it.
- An added case that passes joins the list. An added case that fails is left for the gap run
  (BL-6749), so do not fix it here.

If many cases fail at once, suspect the harness first, as in BL-6191. Update the script's help
example, `VendoredTestFileCount` and the vendored README's tag.

## Acceptance criteria

- [x] `CurlTestCases/Original` matches `tests/data` at `curl-8_24_0`, byte for byte.
- [x] `PassingUpstreamCases.txt` lists no removed case, and every case it dropped because it now fails has a filed task named in Notes.
- [x] `Update-UpstreamTestData.ps1`'s help names `curl-8_24_0`.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Re-vendored at curl-8_24_0 with Update-UpstreamTestData.ps1 (2167 test files; VendoredTestFileCount, the vendored README and the script's help updated). Ratchet: 2043 cases before, 37 out (6 gone upstream, 29 fixes, 2 getrlimit), 21 in, 2027 after.

Harness changes (Curl.Conformance.UnitLibrary, gates measured):
- `UpstreamToolFeatures` gains `md5` and `sha256`: 8.24.0's cases name them beside `digest`, AWS and httpsig, and Curl has both; 248 cases were skipped without them) and `python` (named by the DICT and telnet cases, whose Python servers the harness emulates). `UpstreamHttp2Front` reports `nghttpx` when the runner has the HTTP/2 stand-in (`UpstreamCaseRunner.Http2ServerFeature`, as `nghttpx-h3` is for HTTP/3), so the 8.24.0 HTTP/2 cases still run; tests in UpstreamStandInFrontsTests.
- 8.24.0 dropped the trailing `QUIT` from every FTP case's `<protocol>` (239 lines) and kept `<strip>QUIT` in six; `UpstreamCaseVerification` now strips `^QUIT` from both sides when the case has an FTP server (`FtpQuitStrips`; unit tests in UpstreamCaseVerificationTests).
- Tests naming removed cases lost their rows: proxy-port row 150, connection-reuse rows 1418, 1419.

Removed from the ratchet because the upstream file is gone (BL-6742's NTLM removals were already out; the 1611/1612/1615 unit cases are gone with their code): 82 1418 1419 1611 1612 1615.

Changed cases that now FAIL and left the list - BL-6748 files a Fix task for each (29): 31 (cookie jar expiry), 392 (secure cookies over localhost), 423 (-w url.* path normalisation), 428 (env expansion in -K, Content-Length 67 vs 68), 430 (-K with --next --data), 459 (config file quoting message), 551 (libtest 551 changed, not ported), 722 (IPFS with HSTS gateways), 786 and 790 (--variable byte ranges), 1015 (--data-urlencode), 1020 (-Y range on file://), 1185 (checksrc), 1210 (-J without Content-Disposition), 1404 (--libcurl -F), 1449 (FTP range integer overflow, exit 33), 1488 (symbols-in-versions check throws ArgumentOutOfRange), 1490 (file:// upload with --limit-rate 1 never finishes), 1520 (SMTP dot-stuffing, extra QUIT), 1554 (shared connection cache libtest), 1558 (file:// range/premature EOF), 1624 (--url-query with file/stdin forms), 1627 (Curl_get_scheme unit), 1654 (alt-svc), 1671 (-w header JSON latin1 escapes), 1683 (--no-clobber retry), 2824 (proxy CONNECT 407 chunked/close-delimited), 3038 (etag with -J), 3221 (Digest with CRLF/non-ASCII username).

Changed cases now SKIPPED, left the list, no Fix task (upstream's runtests skips them without the feature too): getrlimit 1905 2380. (The nghttpx, python cases 358 359 471 1450 1452 1700 1702 1800 2400-2404 2406 2407 3555 stay on the list after the feature changes above.)

Added to the ratchet (pass): 1705 (back, BL-6741), 465 1697 1717 1718 1719 1878 2096 2111 2312 2785 3150 3773 3774 3980 4274 4645 4658 5031 and 5034 5035 of BL-6743's 5033-5037. 5033, 5036 and 5037 do not pass (left for the gap run, BL-6749), as do the other new cases. Also passing but not listed, being old unlisted cases: 7 209 1448 2046 2047 2501.
## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 034a904c 9d1e1422 cb29935d 44447f62.
- 2026-12-16: Doing -> Done. Upstream test data re-vendored at curl-8_24_0; ratchet green, 29 failing changed cases listed for BL-6748
