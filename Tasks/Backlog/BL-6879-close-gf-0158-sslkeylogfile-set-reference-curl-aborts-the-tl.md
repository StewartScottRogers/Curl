---
id: BL-6879
title: Close GF-0158: SSLKEYLOGFILE set: reference curl aborts the TLS connection (exit 56), Curl completes the GET (exit 0)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Tls.UnitLibrary, Curl.Tls.UnitTests]
requirement: none
created: 2026-12-18
completed:
---
# BL-6879 — Close GF-0158: SSLKEYLOGFILE set: reference curl aborts the TLS connection (exit 56), Curl completes the GET (exit 0)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0158 (SSLKEYLOGFILE set: reference curl aborts the TLS connection (exit 56), Curl completes the GET (exit 0)), so a later gap analysis measures each of `environment:SSLKEYLOGFILE` as `match`.

## Context

- Finding: GF-0158, filed by the gap analysis office (ADR-0433).
- Area: environment. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `environment:SSLKEYLOGFILE`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/_ENVIRONMENT.md`, `docs/libcurl/libcurl-env.md`, `docs/cmdline-opts/config.md` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Recipe SSLKEYLOGFILE=<temp>/gap-keylog.txt with a loopback TLS server, curl --no-progress-meter --cacert <root> --ssl-revoke-best-effort https://127.0.0.1:<port>/. Expected (reference): exit 56; stdout ''; stderr 'curl: (56) Recv failure: Connection was aborted'; request none; keylog file absent. Actual (Curl): exit 0; stdout ''; stderr ''; request 'GET / HTTP/1.1'; keylog file absent. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-EnvironmentGap.ps1 -OutFile $env:TEMP\environment.json

Suggestion, copied from the finding:

Make the variable's effect match the reference. In both builds the key log file is absent afterwards, so Curl does not write one either. The difference is that the reference's connection is aborted with exit 56 (Recv failure) when SSLKEYLOGFILE is set, and Curl's succeeds. First confirm in Curl.Console's TLS path (Curl.Tls.UnitLibrary and the code that builds the TLS connection options) how SSLKEYLOGFILE is read. Then make Curl's handling of the variable match the reference's observable result for this recipe, as docs/cmdline-opts/_ENVIRONMENT.md (SSLKEYLOGFILE) describes. Add a focused unit test in the fixed library's .UnitTests project.

## Acceptance criteria

- [ ] `environment:SSLKEYLOGFILE`: Curl answers what curl 8.24.0 answers, `exit 56; stdout ''; stderr 'curl: (56) Recv failure: Connection was aborted'; request none; written absent`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-18: Created.
