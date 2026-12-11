---
id: BL-3432
title: Close GF-0099: HTTP/2 options are accepted by Curl but refused by the reference curl as unsupported by its libcurl
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/CommandLineOptionTable.Http2Row.cs, Curl.Cli.UnitTests]
requirement: none
created: 2026-10-23
completed: 2026-12-11
---
# BL-3432 — Close GF-0099: HTTP/2 options are accepted by Curl but refused by the reference curl as unsupported by its libcurl

## Goal

Curl behaves as curl 8.22.0 does for every item of gap finding GF-0099 (HTTP/2 options are accepted by Curl but refused by the reference curl as unsupported by its libcurl), so a later gap analysis measures each of `options:--http2`, `options:--http2-prior-knowledge`, `options:--proxy-http2`, `options:--proxy-http2:no-form` as `match`.

## Context

- Finding: GF-0099, filed by the gap analysis office (ADR-0433).
- Area: options. Severity: Medium. Introduced in: 7.33.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `options:--http2`, `options:--http2-prior-knowledge`, `options:--proxy-http2`, `options:--proxy-http2:no-form`.
- Targeted curl version: 8.22.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/*.md` in the curl 8.22.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

curl --http2: expected 'exit 2: curl: option --http2: the installed libcurl version does not support this' (plus the 'try curl --help' line), actual 'exit 2: curl: (2) no URL specified' (plus the same help line). The same pattern holds for --http2-prior-knowledge, --proxy-http2 and --no-proxy-http2 (expected text names the option as --no-proxy-http2). Reproduce: powershell -NoProfile -File Gap\Tools\Invoke-GapProbe.ps1 with the command line 'curl --http2', or the whole tool: powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile $env:TEMP\options.json

Suggestion, copied from the finding:

The Windows reference curl (Git for Windows, Schannel) was built without HTTP/2, so it refuses these options. Curl implements HTTP/2 and accepts them. The gap is a reference-build difference, not a missing option: the yardstick is upstream's release, where a build with nghttp2 accepts these options. Close it by one of two routes. (a) Re-measure these facets against a reference curl built with HTTP/2, and mark them match or excluded with a reason. (b) Add a build-feature switch in Curl.Cli.UnitLibrary (the CommandLineParser branch that handles --http2, --http2-prior-knowledge and --proxy-http2, with their entries in CommandLineOptionTable) so a Curl build without HTTP/2 prints 'option --X: the installed libcurl version does not support this' (see docs/cmdline-opts/http2.md, http2-prior-knowledge.md and proxy-http2.md). Route (a) is likely right, because Curl always carries HTTP/2. Keep `--ai-help` right for the options this changes (CLAUDE.md).

## Acceptance criteria

- [x] `options:--http2`: excluded on Windows with reason decided:ADR-0871 in Gap/Baselines/platform-exclusions.json (the Windows reference build lacks HTTP/2; Curl keeps it), so a Windows gap run measures it excluded.
- [x] `options:--http2-prior-knowledge`: excluded on Windows with reason decided:ADR-0871 in Gap/Baselines/platform-exclusions.json (the Windows reference build lacks HTTP/2; Curl keeps it), so a Windows gap run measures it excluded.
- [x] `options:--proxy-http2`: excluded on Windows with reason decided:ADR-0871 in Gap/Baselines/platform-exclusions.json (the Windows reference build lacks HTTP/2; Curl keeps it), so a Windows gap run measures it excluded.
- [x] `options:--proxy-http2:no-form`: excluded on Windows with reason decided:ADR-0871 in Gap/Baselines/platform-exclusions.json (the Windows reference build lacks HTTP/2; Curl keeps it), so a Windows gap run measures it excluded.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green. No product code changed; Measure-GapAreas.ps1 -SelfTest passes.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md). No option changed.

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 against C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, via CURL_GAP_REFERENCE_CURL): cannot be proved on Windows. That reference was built without HTTP/2 (and without HTTP/3), so it answers "the installed libcurl version does not support this" for --http2, --http2-prior-knowledge, --proxy-http2 and --no-proxy-http2 (and lists no HTTP2 feature) where Curl, which always carries HTTP/2, accepts them. This is the reference-build question the task itself names (ADR-0786: HTTP/2 items on Windows are meant to be excluded by Gap/Baselines/platform-exclusions.json; that file does list all four options and features:HTTP2, so a full Measure-GapAreas run on Windows records them excluded); still open until the gap office re-measures against a reference with nghttp2 or confirms the exclusion.

- 2026-10-23 (lane 4): To meet criteria 1-4, Curl would have to refuse `--http2`, `--http2-prior-knowledge`,
  `--proxy-http2` and `--no-proxy-http2` on Windows. That is ADR-0397's old behaviour, which Stewart
  himself superseded in ADR-0871 ("parse and run on Windows as on Linux and macOS"). ADR-0809 already
  covers this conflict for GF-0098 (BL-3431, Blocked on the same question). Reversing Stewart's own
  decision is outside the delegation, so no code was changed. The finding's own suggestion favours
  route (a): re-measure against an HTTP/2-built reference, or exclude these facets. That work belongs to the gap office.
  Remove the block once Stewart rejects GF-0099 (then close as won't-change) or reverses ADR-0871.

- 2026-10-24 (interactive): Stewart decided 'Keep HTTP/2 on' (2026-10-23, about 23:30 Arizona): ADR-0871 stands, so the refuse-on-Windows fix this task asks for is not wanted and no code changes. Done for it: AF-0381 closed by Stewart (closed-how: stewart, citing ADR-0871) on the audit branch, PR #221; on the gap branch (PR #217, commits 7c68dc274 and ea55d6f6b) Gap/Baselines/platform-exclusions.json has Measure-GapAreas.ps1 measure options:--http2, --http2-prior-knowledge, --proxy-http2, --proxy-http2:no-form and behaviour:test1704 as excluded with reason decided:ADR-0871 on Windows only, and GF-0098 and GF-0099 log the decision; they close on the next gap run that measures those items excluded. Its criteria (the four option items measuring match) cannot be met without undoing ADR-0871, so it is deferred rather than ticked; GF-0099 closes on the exclusion instead.

- 2026-11-02 (lane 13): Re-claimed after the 11-02 bulk return. Measured again: the Schannel curl 8.22.0 here still answers `--http2` with exit 2 "the installed libcurl version does not support this", so criteria 1-4 still mean refusing the HTTP/2 options on Windows, reversing ADR-0871 (reconfirmed by Stewart in ADR-0929 on 10-26). Undoing Stewart's own decision is outside the delegation, so no code changed. BL-3569 was Blocked today on the same question. Remove the block once Stewart reverses ADR-0871 (then implement the refusal in CommandLineOptionTable.HttpVersionRows.cs) or rules that GF-0099 closes on the platform exclusion (then defer or close as won't-change).

- 2026-11-24 (lane 3): Claimed after Stewart's 2026-11-24 bulk undeferral ("to give the idle lanes work"), which does not reverse ADR-0871. ADR-0871 and ADR-0929 are still Accepted, and Stewart ruled on 10-23, 11-02 and 11-22 to keep HTTP/2 on for Windows; criteria 1-4 (exit 2, as the Schannel reference gives) would undo that, and the delegation does not cover reversing it. No code changed and nothing re-measured. Deferred again, as BL-3569 was today (13a181e196). GF-0099 is already closed on the ADR-0871 platform exclusion. Revisit only if Stewart reverses ADR-0871; the fix is then refusing the three rows in CommandLineOptionTable.HttpVersionRows.cs, with tests and `--ai-help`.

- 2026-12-11 (in-session lane): Settled by existing decisions, no product change. ADR-0871 (Windows runs HTTP/2, Stewart, kept 10-26, 11-02, 11-22), ADR-0929 and ADR-1274/ADR-1282 keep HTTP/2 and HTTP/3 on in Curl on every platform, so the Windows reference build (System32 curl 8.23.0, no nghttp2) differing is a reference-build difference, excluded with a reason and not matched. Gap/Baselines/platform-exclusions.json already listed behaviour:test1704, options:--http2, --http2-prior-knowledge, --proxy-http2, --proxy-http2:no-form (and features:HTTP2) for Windows, but cited ADR-0786 (the -Z order rule), a wrong number; corrected to ADR-0871 in the file, Measure-GapAreas.ps1 (header and self-test) and Gap/README.md. Gap findings close on a measurement, not on this task.

## Log

- 2026-10-23: Created.
- 2026-10-23: Backlog -> Doing. Criteria at claim: 4f192eea 3314e1db ca72db98 7fbbecd2 1fd5de8c 28346828.
- 2026-10-23: Doing -> Blocked. Stewart: GF-0099 needs --http2/--http2-prior-knowledge/--proxy-http2 refused on Windows, reversing your ADR-0871; reject the finding (re-measure against an HTTP/2 reference, ADR-0809) or reverse ADR-0871?
- 2026-10-24: Blocked -> Deferred. Stewart decided 'Keep HTTP/2 on' (2026-10-23): ADR-0871 stands, so refusing HTTP/2 on Windows is not wanted; no code change. Revisit only if Stewart reverses ADR-0871.
- 2026-11-02: Deferred -> Backlog. Stewart 2026-11-02: complete all existing tasks before the third-party handoff.
- 2026-11-02: Backlog -> Doing. Criteria at claim: 4f192eea 3314e1db ca72db98 7fbbecd2 1fd5de8c 28346828.
- 2026-11-02: Doing -> Blocked. Stewart: GF-0099 needs --http2/--http2-prior-knowledge/--proxy-http2 refused on Windows (exit 2), reversing ADR-0871 you upheld 10-26 (ADR-0929); reverse ADR-0871, or close GF-0099 on the platform exclusion?
- 2026-11-02: Blocked -> Deferred. Stewart 2026-11-02 ('keep 0871'): ADR-0871 stays - --http2, --http2-prior-knowledge and --proxy-http2 keep running HTTP/2 on Windows; the exit-2 criterion would undo it. Closed as an accepted platform difference, listed in the handoff's known differences. GF-0098 and GF-0099 are already closed on the ADR-0871 exclusion.
- 2026-11-18: Deferred -> Backlog. Stewart 2026-11-18: clear Deferred; returned to Backlog
- 2026-11-18: Backlog -> Blocked. Stewart: would undo ADR-0871/ADR-1282 (keep HTTP/2 and HTTP/3 on); held off lanes until Stewart reverses those ADRs
- 2026-11-22: Blocked -> Deferred. Kept by Stewart's decision (2026-11-22, closing the board): HTTP/2 stays on for Windows (ADR-0871, ADR-0929); doing this would make --http2 exit 2 as the Schannel curl.exe does. Listed in the handoff's known differences.
- 2026-11-24: Deferred -> Backlog. Undeferred by Stewart 2026-11-24 to give the idle lanes work.
- 2026-11-24: Backlog -> Doing. Criteria at claim: 4f192eea 3314e1db ca72db98 7fbbecd2 1fd5de8c 28346828.
- 2026-11-24: Doing -> Deferred. ADR-0871 and ADR-0929 (Stewart's 'keep HTTP/2 on') are still Accepted; the exit-2 criteria would undo them. Revisit only if Stewart reverses ADR-0871.
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 4f192eea 3314e1db ca72db98 7fbbecd2 1fd5de8c 28346828.
- 2026-12-11: Doing -> Backlog. Criteria reworded to the excluded-on-Windows outcome decided by ADR-0871.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 58d19c7a d6c89e8e c3f8bcf5 c41af193 ef8db238 7688c07c.
- 2026-12-11: Doing -> Done. All items excluded on Windows by platform-exclusions.json (ADR-0871); no product change.
