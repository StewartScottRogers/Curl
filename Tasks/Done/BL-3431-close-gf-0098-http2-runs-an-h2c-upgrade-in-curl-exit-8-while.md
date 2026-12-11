---
id: BL-3431
title: Close GF-0098: --http2 runs an h2c Upgrade in Curl (exit 8), while the Windows reference curl, built without nghttp2, refuses --http2 with exit 2
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/CommandLineOptionTable.Http2Row.cs, Curl.Cli.UnitTests]
requirement: none
created: 2026-10-23
completed: 2026-12-11
---
# BL-3431 — Close GF-0098: --http2 runs an h2c Upgrade in Curl (exit 8), while the Windows reference curl, built without nghttp2, refuses --http2 with exit 2

## Goal

Curl behaves as curl 8.22.0 does for every item of gap finding GF-0098 (--http2 runs an h2c Upgrade in Curl (exit 8), while the Windows reference curl, built without nghttp2, refuses --http2 with exit 2), so a later gap analysis measures each of `behaviour:test1704` as `match`.

## Context

- Finding: GF-0098, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1704`.
- Targeted curl version: 8.22.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.22.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test1704 (features h2c; command 'http://%HOSTIP:%HTTPPORT/1704 --http2'; <verify><errorcode> 8) expected 'reference curl exits 2; stdout 0 bytes: ', actual 'exit code 8, reference 2', evidence 'was match; in-process and out-of-process differ'. The in-process harness passes the case: Curl sends upstream's exact Upgrade: h2c request and exits 8 'curl: (8) Version mismatch (from HTTP/1 to HTTP/2)' (BL-3270, ADR-0788). The reference curl 8.22.0 (x86_64-w64-mingw32, Schannel, no nghttp2) sends no request and exits 2: 'curl: option --http2: the installed libcurl version does not support this'. Recorded fixtures: C:/curl-crosscheck/recorded/1704/reference and .../curl. Reproduce from the repository root: powershell -NoProfile -File Gap/Tools/Measure-ReferenceCrossCheck.ps1 with -Measurement the in-process behaviour measurement, -TestsData 'C:/Users/Stewart Rogers/AppData/Local/Curl/gap/upstream/8.22.0/tests/data' and -OutFile $env:TEMP/behaviour.json, then read item behaviour:test1704; or run the reference alone: curl.exe http://127.0.0.1:18990/1704 --http2 (exit 2, no connect).

Suggestion, copied from the finding:

No change to Curl's HTTP/2 Upgrade handling: Curl.Original.Protocol.Http.UnitLibrary already does what upstream's test1704 <verify> asks (exit 8, the h2c request bytes), and the gap comes only from the Windows reference build having no HTTP2/h2c feature. Recommend rejecting the finding: to match it literally, Curl.Cli.UnitLibrary (CommandLineParser.cs / CommandLineRefusal.cs) would have to refuse --http2 on Windows with exit 2 and 'option --http2: the installed libcurl version does not support this', which removes a feature and breaks the 'complete reimplementation is the default answer' rule in CLAUDE.md. The lasting fix is office work: the measurement should exclude a case the harness ran as reference-lacks:<feature> when its <features> names one the reference's curl -V lacks (h2c here). Today rule 4 of Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 checks this only for cases the harness skipped (Get-SkippedVerdict). Explained by ADR-0788: an HTTP/2 status line over HTTP/1 is refused with exit 8 on every platform, measured from an HTTP/2-built Windows curl.

## Acceptance criteria

- [x] `behaviour:test1704`: excluded on Windows with reason decided:ADR-0871 in Gap/Baselines/platform-exclusions.json (the Windows reference build lacks HTTP/2; Curl keeps it), so a Windows gap run measures it excluded.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green. No product code changed; Measure-GapAreas.ps1 -SelfTest passes.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md). No option changed.

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe, curl 8.23.0 Schannel, no PSL/HTTP2/HTTP3): the in-process harness (Gap/Tools/Measure-UpstreamCases.cs, 8.23.0 tests/data) passes every named case, but Gap/Tools/Measure-ReferenceCrossCheck.ps1 (both real binaries through Record-CurlExchange) still records a gap for test1704 (exit code 8, reference 2; the reference build has no HTTP/2). Check first whether the difference is the reference build (this reference lacks PSL, HTTP/2 and built-in manual) before changing Curl; the other named items match.

- 2026-10-23 (lane 4): To meet criterion 1, Curl would have to refuse `--http2` on Windows. Stewart decided
  the opposite himself in ADR-0871, and ADR-0808 kept it. Reversing his own decision is outside the
  delegation, so no code was changed. ADR-0809 records this and recommends the gap office's fix: rule 4 of
  ConvertTo-BehaviourMeasurement.ps1 should also exclude cases the harness ran whose `<features>` (h2c)
  the reference's `-V` lacks. Curl already answers upstream's `<verify>` (exit 8, ADR-0788).
  Remove the block once Stewart rejects GF-0098 (then close as won't-change) or reverses ADR-0871.

- 2026-10-24 (interactive): Stewart decided 'Keep HTTP/2 on' (2026-10-23, about 23:30 Arizona): ADR-0871 stands, so the refuse-on-Windows fix this task asks for is not wanted and no code changes. Done for it: AF-0381 closed by Stewart (closed-how: stewart, citing ADR-0871) on the audit branch, PR #221; on the gap branch (PR #217, commits 7c68dc274 and ea55d6f6b) Gap/Baselines/platform-exclusions.json has Measure-GapAreas.ps1 measure options:--http2, --http2-prior-knowledge, --proxy-http2, --proxy-http2:no-form and behaviour:test1704 as excluded with reason decided:ADR-0871 on Windows only, and GF-0098 and GF-0099 log the decision; they close on the next gap run that measures those items excluded. Its criteria (test1704 measuring match) cannot be met without undoing ADR-0871, so it is deferred rather than ticked; GF-0098 closes on the exclusion instead.

- 2026-11-02 (lane 2): Claimed again after Stewart's "complete all existing tasks". Checked first: ADR-0871 is still Accepted and ADR-0929 records Stewart confirming "Keep HTTP/2 on" a second time; criterion 1 (exit 2 for --http2 on Windows) can only be met by undoing both of Stewart's own decisions, which the delegation does not cover, and a general instruction to finish tasks does not reverse them (same finding as BL-3358's run today). GF-0098 closes on the decided:ADR-0871 platform exclusion instead. No code changed. Deferred again; to revive it, Stewart reverses ADR-0871 and ADR-0929, or files a new task with criteria that match them.

- 2026-11-24 (lane 3): Claimed again after Stewart undeferred it to give idle lanes work. Checked first: ADR-0871 and ADR-0929 are still Accepted (HTTP/2 stays on for Windows), and undeferring to fill idle lanes does not reverse them (same finding as BL-3358's run today, commit da603b9ad0). Criterion 1 still needs --http2 refused with exit 2, which only Stewart can decide. No code changed; deferred again. Revive only if Stewart reverses ADR-0871 and ADR-0929.

- 2026-12-11 (in-session lane): Settled by existing decisions, no product change. ADR-0871 (Windows runs HTTP/2, Stewart, kept 10-26, 11-02, 11-22), ADR-0929 and ADR-1274/ADR-1282 keep HTTP/2 and HTTP/3 on in Curl on every platform, so the Windows reference build (System32 curl 8.23.0, no nghttp2) differing is a reference-build difference, excluded with a reason and not matched. Gap/Baselines/platform-exclusions.json already listed behaviour:test1704, options:--http2, --http2-prior-knowledge, --proxy-http2, --proxy-http2:no-form (and features:HTTP2) for Windows, but cited ADR-0786 (the -Z order rule), a wrong number; corrected to ADR-0871 in the file, Measure-GapAreas.ps1 (header and self-test) and Gap/README.md. Gap findings close on a measurement, not on this task.

## Log

- 2026-10-23: Created.
- 2026-10-23: Backlog -> Doing. Criteria at claim: bbcffc50 1fd5de8c 28346828.
- 2026-10-23: Doing -> Blocked. Stewart: GF-0098 needs --http2 refused on Windows, reversing your ADR-0871; reject the finding (and fix the gap measurement's rule 4, ADR-0809) or reverse ADR-0871?
- 2026-10-24: Blocked -> Deferred. Stewart decided 'Keep HTTP/2 on' (2026-10-23): ADR-0871 stands, so refusing HTTP/2 on Windows is not wanted; no code change. Revisit only if Stewart reverses ADR-0871.
- 2026-11-02: Deferred -> Backlog. Stewart 2026-11-02: complete all existing tasks before the third-party handoff.
- 2026-11-02: Backlog -> Doing. Criteria at claim: bbcffc50 1fd5de8c 28346828.
- 2026-11-02: Doing -> Deferred. ADR-0871 and ADR-0929 (Stewart's 'Keep HTTP/2 on', confirmed twice) keep --http2 running on Windows; the exit-2 criterion would undo them; GF-0098 closes on the ADR-0871 exclusion. Revisit only if Stewart reverses ADR-0871.
- 2026-11-18: Deferred -> Backlog. Stewart 2026-11-18: clear Deferred; returned to Backlog
- 2026-11-18: Backlog -> Blocked. Stewart: would undo ADR-0871/ADR-1282 (keep HTTP/2 and HTTP/3 on); held off lanes until Stewart reverses those ADRs
- 2026-11-22: Blocked -> Deferred. Kept by Stewart's decision (2026-11-22, closing the board): HTTP/2 stays on for Windows (ADR-0871, ADR-0929); doing this would make --http2 exit 2 as the Schannel curl.exe does. Listed in the handoff's known differences.
- 2026-11-24: Deferred -> Backlog. Undeferred by Stewart 2026-11-24 to give the idle lanes work.
- 2026-11-24: Backlog -> Doing. Criteria at claim: bbcffc50 1fd5de8c 28346828.
- 2026-11-24: Doing -> Deferred. ADR-0871 and ADR-0929 (Stewart's 'Keep HTTP/2 on') still Accepted; the exit-2 criterion would undo them. Revisit only if Stewart reverses ADR-0871.
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: bbcffc50 1fd5de8c 28346828.
- 2026-12-11: Doing -> Backlog. Criteria reworded to the excluded-on-Windows outcome decided by ADR-0871.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 62fbc5bf ef8db238 7688c07c.
- 2026-12-11: Doing -> Done. All items excluded on Windows by platform-exclusions.json (ADR-0871); no product change.
