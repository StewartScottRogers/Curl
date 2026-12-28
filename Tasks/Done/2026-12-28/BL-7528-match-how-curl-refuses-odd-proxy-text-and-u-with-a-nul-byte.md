---
id: BL-7528
title: Match how curl refuses odd proxy text and -U with a NUL byte
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/RefusedBeforeTheTransferTests.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.UrlSetup.cs, Transfer/Core/Curl.Core.UnitLibrary/ProxyUrlParser.cs, Transfer/Core/Curl.Core.UnitTests/ProxyUrlParserTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.Setup.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferProxySelection.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7528 — Match how curl refuses odd proxy text and -U with a NUL byte

## Goal

A proxy or proxy user curl 8.24.0 refuses is refused with its words, its exit code and at its moment.

## Context

Found by session lane 3 on 2026-12-28 during BL-7502, all measured with curl 8.24.0 on Windows and Linux.

- `-x 'http://a b'`: curl says `Bad hostname`, Curl `Malformed input to a URL function`.
- `-x 'http://a%00@h:1'`: curl ends with exit 3; Curl does not.
- `-v` with a proxy variable whose value is refused: curl first writes `* Uses proxy env variable http_proxy == '...'`; Curl does not.
- `-U a%00:b` with a URL that does not parse: curl refuses `-U` first, exit 3 without a retry; Curl reads the URL first and retries it under `--retry-all-errors`.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in b64aa958b3, session lane 6, 2026-12-28.
- A user or password in a proxy that decodes to a byte below 0x20 is exit 3, `URL using bad/illegal format or missing URL`. `-U` with a NUL byte is refused before the URL is read, so it is not retried. A URL that cannot take its `-G` or `--url-query` query is still reported first, as in curl (BL-7529).
- Measured 2026-12-28 with curl 8.24.0, 80 command lines on Linux and 77 on Windows (Schannel build): every proxy-text and `-U` case is equal. What still differs has other causes: `ldap` and `smb`, which the reference builds leave out, and the `sftp` and `tftp` lines filed as BL-7546.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52304177131), before the last three rebases; the solution build and the tests of the changed areas passed on Windows after the second; the third brought nothing into the changed projects.

- 2026-12-28, session lane 6: the first point (`Bad hostname`) and the third (the variable's line before a refusal) were done by BL-7407. The second (`a%00@` in the proxy) and the fourth (`-U` with a NUL byte) remain.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52316868630 passed
