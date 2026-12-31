---
id: AF-1094
title: ADR-0378 says an unknown --ech mode fails with exit 43 everywhere, not 2; Curl refuses every --ech with exit 2
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Planning/Decisions/ADR-0378-an-unknown-ech-mode-fails-the-transfer-with-exit-43-as-the-ech-build-does.md:unknown-ech-mode-exit:stale-adr
reproduction: none
task: BL-7571
tasks: BL-7571
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1094 - ADR-0378 says an unknown --ech mode fails with exit 43 everywhere, not 2; Curl refuses every --ech with exit 2

## Summary

High finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-0378-an-unknown-ech-mode-fails-the-transfer-with-exit-43-as-the-ech-build-does.md:40`: ADR-0378 says an unknown --ech mode fails with exit 43 everywhere, not 2; Curl refuses every --ech with exit 2. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-0378-an-unknown-ech-mode-fails-the-transfer-with-exit-43-as-the-ech-build-does.md:40`

Status is Accepted, and the ADR never mentions ADR-0918. It says Curl follows the ECH build everywhere (line 28) and that a script 'sees exit 43 rather than exit 2' (line 40). ADR-0918 decided that --ech is refused on every platform unless the parse reads as an ECH build, and that the executable never turns that on; CommandLineOption.cs:166 does this. ADR-0327 and ADR-0359, which describe --ech working from the command line, are also Accepted without mentioning ADR-0918.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path 'Documentation/Planning/Decisions/ADR-0378-*.md','Documentation/Planning/Decisions/ADR-0327-*.md','Documentation/Planning/Decisions/ADR-0359-*.md' -Pattern '0918'; & 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -q -sS --ech bogus http://127.0.0.1:1/; "exit $LASTEXITCODE"
```

- Expected: exit 43 with 'setopt 0x2855 got bad argument', or a status line naming ADR-0918
- Actual: No mention of 0918; curl: option --ech: the installed libcurl version does not support this; exit 2

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Line 3 of ADR-0378 marks it superseded by ADR-0918, and line 3 of ADR-0327 and ADR-0359 marks them amended by it. `--ech bogus` exits 2.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
