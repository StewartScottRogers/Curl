---
id: BL-6852
title: Close GF-0153: test82, which curl 8.24.0 removed, was still measured on Linux because the run used 8.23.0's cases (on linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-16
completed:
---
# BL-6852 — Close GF-0153: test82, which curl 8.24.0 removed, was still measured on Linux because the run used 8.23.0's cases (on linux)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0153 (test82, which curl 8.24.0 removed, was still measured on Linux because the run used 8.23.0's cases), so a later gap analysis measures each of `behaviour:test82` as `match`.

## Context

- Finding: GF-0153, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: linux, measured against curl 8.24.0 built from the release tarball with OpenSSL by the gap-platforms workflow (.github/workflows/gap-platforms.yml, ADR-0505). This gap is linux's own: Windows does not show it.
- Lanes test only on Windows, so a lane cannot see this gap pass locally. The proof is the gap-platforms workflow (run it on the branch: gh workflow run gap-platforms.yml -f ref=<branch>) or the CI job on linux passing a test that pins each item; write those tests platform-neutral or mark them for linux.
- Items: `behaviour:test82`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test82 (an HTTP proxy that requires NTLM, sent Basic): expected 'reference curl exits 0; stdout 0 bytes: ', actual 'request differs at byte 136', evidence 'was match; in-process and out-of-process differ'. Byte 136 is the minor version digit of User-Agent: curl/8.23.0 against curl/8.24.0. The case is in 8.23.0's tests/data and not in 8.24.0's, whose RELEASE-NOTES say 'NTLM: drop support [162]'. Reproduce: Test-Path "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data/test82" prints False.

Suggestion, copied from the finding:

Make no change to Curl's product code. The cause is the same stale target as behaviour:platform-run-target-older-than-office-target. It is a separate group because a run against 8.24.0 will not measure test82 at all, and Write-GapFindings.ps1 does not close a finding on an absent item; kept in the large group, it would hold that finding open. Reject or close this finding by hand, or teach Write-GapFindings.ps1 to close an item whose case the target release no longer has. Explained by ADR-1641 and ADR-1642: the move to 8.24.0 and NTLM leaving Curl's own behaviour.

## Acceptance criteria

- [ ] `behaviour:test82`: Curl answers what curl 8.24.0 answers on linux, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [ ] The gap-platforms workflow run on the branch (or the CI job on linux) passes for the named items; lanes test only on Windows, so a green Windows run alone does not close this task.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-17: Backlog -> Deferred. GF-0153 closed by hand on the gap branch: test82 was removed upstream in 8.24.0 (tests/data/test82 is 404 at curl-8_24_0); no Curl change is owed
