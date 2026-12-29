---
id: BL-7407
title: Print the Uses proxy env variable line before refusing a Unicode proxy name as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/TransferProxySelectionPreProxyTests.cs, Transfer/Core/Curl.Core.UnitLibrary/ProxyUrlParser.cs, Transfer/Core/Curl.Core.UnitTests/ProxyUrlParserTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Traces.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.Setup.cs, Transfer/Engine/Curl.Engine.UnitTests/EngineCompositionRefusedProxyTests.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-28
---
# BL-7407 — Print the Uses proxy env variable line before refusing a Unicode proxy name as curl does

## Goal

`-v` with a Unicode `http_proxy` and no UTF-8 locale writes the environment variable line before the refusal, as curl does.

## Context

Measured 2026-12-26 (BL-7387): curl 8.24.0 writes `* Uses proxy env variable http_proxy == 'http://bücher.example:18111'` and then `curl: (3) URL using bad/illegal format or missing URL`; Curl writes only the second line. Whether other proxy parse failures (exit 5 and 7) differ the same way was not measured.

## Acceptance criteria

- [x] The command above writes both lines as curl 8.24.0 does, pinned by a unit test.

## Notes

- Done in f41a2daba2, session lane 6, 2026-12-28.
- Cause: the line was written only once a proxy was chosen. It now comes before a refusal as well.
- Other refusals did differ the same way: a bad host, port, IPv6 address or path (exit 5) and an unknown scheme (exit 7) all come after the variable's line, and are fixed too.
- Found with it and fixed: a space or control character in proxy text was always `Malformed input to a URL function`; curl 8.24.0 names the part, as in a URL (`Bad hostname`, `Bad user`, `Bad path` and so on). 29 command lines equal curl's on Windows and 18 on Linux.
- This also settles the first and third points of BL-7528.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52273091222), before the last rebase; the build and the tests of the changed areas passed on Windows after it.

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 4bf87281.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
