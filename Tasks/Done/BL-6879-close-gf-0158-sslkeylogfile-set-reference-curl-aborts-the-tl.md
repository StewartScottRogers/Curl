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
completed: 2026-12-28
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

- [x] `environment:SSLKEYLOGFILE`: Curl answers what curl 8.24.0 answers, `exit 56; stdout ''; stderr 'curl: (56) Recv failure: Connection was aborted'; request none; written absent`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Closed on evidence: gap run 2026-12-28_2044 on a89919bbf4 measured environment:SSLKEYLOGFILE on Windows as match and closed GF-0158. The exit 56 in the criterion was the recorder giving up after 1 s, not curl; PR #509 fixed the recorder. Build and fast tests: CI run 52442312212 passed on the code measured. No option was added or changed here.

Measured 2026-12-18 on Windows against the gap run's reference curl (Git for Windows 2.98.0-rc2 ucrt64 curl 8.24.0 Schannel, "libcurl is Debug-enabled") with Record-CurlExchange.ps1 -Tls -TlsRootCertificateFile, GET https://127.0.0.1:<port>/ --no-progress-meter --ssl-revoke-best-effort --cacert <root>:
- SSLKEYLOGFILE set: 52 runs, 51 exit 0 with `GET / HTTP/1.1` recorded, 1 exit 56 `curl: (56) Recv failure: Connection was aborted` with no request (the finding's answer). Key log file absent in all 52. Includes 6 runs with HOME/USERPROFILE/APPDATA/CURL_HOME/XDG_CONFIG_HOME pointed at an empty folder, as the gap probe does.
- SSLKEYLOGFILE unset: 39 runs, 39 exit 0.
- C:\Windows\System32\curl.exe (8.23.0 Schannel release build), variable set: 3 runs, 3 exit 0.
So the abort is not deterministic and is not tied to the variable (1 in 52 against 0 in 39 cannot tell them apart).
Upstream curl 8.24.0 source: lib/vtls/schannel*.c contain no "keylog" at all; Curl_tls_keylog_open (lib/vtls/keylog.c, the only reader of SSLKEYLOGFILE) is called only from gtls.c, openssl.c and rustls.c. vtls.c only logs an infof line when keylogging is enabled. Nothing in 8.24.0 makes Schannel abort because of the variable.
Conclusion: GF-0158 recorded a transient Recv failure of the reference Schannel connection (an rc, Debug-enabled libcurl against the recorder's loopback TLS server), not curl behaviour. Curl's current behaviour (ignore SSLKEYLOGFILE on the Schannel-equivalent path, complete the GET, write no key log) is exactly what curl 8.24.0's code does, so no product change. Copying an exit 56 would make Curl fail a valid transfer at random. Not entered in Known-Upstream-Curl-Defects.md: the evidence shows a flaky measurement, not a proven defect in curl (ADR-1611 needs a plainly buggy curl); no ADR needed.
Gap office (Gap/ is not editable by lanes): re-measure `environment:SSLKEYLOGFILE` on Windows with the reference run several times (it measures `match` 51 of 52 times) or add a platform exclusion for it on Windows with reason "transient reference abort, upstream Schannel ignores SSLKEYLOGFILE (lib/vtls/keylog.c is called only by gtls, openssl, rustls)".
## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 44ec901c 1fd5de8c 28346828.
- 2026-12-18: Doing -> Deferred. GF-0158 does not reproduce deterministically (1 abort in 52 runs with SSLKEYLOGFILE, 0 in 39 without; upstream 8.24.0 Schannel never reads the variable); Curl already matches curl's code. Re-measure or exclude on Windows in the gap office
- 2026-12-19: Evidence changed: gap run 2026-12-18_2049 measured environment:SSLKEYLOGFILE as a gap again on windows, so the gap harness has now hit it in 2 of 2 runs, not the 1 in 52 seen by hand. Look at how the gap tool measures the item (what it sets SSLKEYLOGFILE to, the load it runs under) before re-measuring or excluding. Gap/ changes go through the gap branch in an interactive session.
- 2026-12-19: Deferred -> Backlog. GF-0158 reproduced in the second gap run too (2 of 2), so the transient-flake conclusion no longer holds
- 2026-12-19: Cause found: the gap tool's TLS recorder (Record-CurlExchange.ps1 under Windows PowerShell 5.1) gave up reading the request after its 1 s default on about 1 run in 10, recorded no request and closed the connection, so the reference reported exit 56; it happened with the variable unset too, and for System32 curl 8.23.0. With 10 s, 100 of 100 runs exit 0. No product change: Schannel curl 8.24.0 never reads SSLKEYLOGFILE, so Curl's exit 0 is right. Fixed in the gap tool, gap PR #509.
- 2026-12-19: Backlog -> Blocked. Waits on the next gap run to re-measure environment:SSLKEYLOGFILE on Windows with gap PR #509's recorder fix; an interactive session then closes it
- 2026-12-28: Blocked -> Doing. Criteria at claim: 44ec901c 1fd5de8c 28346828.
- 2026-12-28: Doing -> Done. Gap run 2026-12-28_2044 measured environment:SSLKEYLOGFILE on Windows as match and closed GF-0158
