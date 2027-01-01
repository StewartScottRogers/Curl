---
name: audit-office
description: How the audit office works - its auditors, running RunAudit, its cadence, and triaging, accepting and closing AF findings. Use before running an audit, handling a finding, or changing anything under Audit/ or .claude/agents/audit-*. Interactive sessions only.
---
# Operate the audit office

An independent team of AI auditors audits the dark factory and the code it produced, from
outside the factory's reach (ADR-0267; `Audit/README.md` maps the folder). Five read-only
auditors, each reading `Audit/Instructions/Auditor-Rules.md` and its own method there:

- `audit-quality` (Opus): tests whose names lie, weak assertions, mutants no test kills.
- `audit-security` (Sonnet): fuzzing, constant-time secret comparisons, secrets in output.
- `audit-conformance` (Opus): generated command lines through real curl and Curl, and heavy
  transfers through both for hangs, quadratic blow-up and failures under load.
- `audit-truthfulness` (Opus): names, doc comments, documents, ADRs and script help.
- `audit-process` (Sonnet): the factory's logs, git history and CI runs.

No audit compares Curl's speed, memory or binary size with curl's (Stewart, 2026-10-13): C curl
will always be faster and smaller, so Curl never tries to match or beat it there; only behaviour
must match, and performance counts only when it breaks behaviour. The `audit-performance`
auditor was retired that day (BL-2132).

`audit-seeder` (Sonnet) plants known defects from the encoded catalogue in
`Audit/PlantedDefects/` before each audit, at least one per auditor, so each auditor's
catch rate is measured. An auditor that misses a defect planted for it, returns no report
block, or changes the audited tree is **unreliable** on that audit's scorecard: its numbers
are marked, and its re-audits close nothing on its word alone (ADR-0422).

Audit paths are `Audit/` and `.claude/agents/audit-*` (ADR-0267), and the gap analysis
office's `Gap/` and `.claude/agents/gap-*` (ADR-0433); the guard files that protect them -
`.claude/hooks/guard-audit-paths.ps1`, `.claude/settings.json`, `.github/workflows/ci.yml`
and `.claude/skills/task-board/task-board.ps1` - change only through the `audit` branch
too. Four guards keep the factory out: tasks that touch an audit path or a guard file are
interactive only, and `task-board.ps1` refuses a lane filing or claiming one (BL-1209); every factory process carries `CURL_DARK_FACTORY_LANE`, and the PreToolUse
hook `.claude/hooks/guard-audit-paths.ps1` refuses it any read or change of an audit path;
the CI job `audit-guard` (`Audit/Guard/Test-AuditPathsUntouched.ps1`, required on `master`)
fails when `work/dark-factory` changes one; and audit work is done on the `audit` branch,
whose pull requests an interactive session merges once CI is green (the standing exception
in the root `CLAUDE.md`, "Git and GitHub"). A lane that meets an audit path stops and leaves it to an interactive
session.

From a session, run an audit as a background command without `-NewTab` (Stewart, 2026-12-02: no console windows or
herdr tabs); the `-NewTab` form below is for a person at a terminal. Run an audit with `Audit\RunAudit.cmd -NewTab` (in herdr, like the factory; never with
`Start-Process`); on Linux and macOS, with `Audit/RunAudit.sh -NewTab` (PowerShell 7, `pwsh`,
required; same arguments, BL-3927). `-Auditors` picks some of the five (and warns about any left out that have
accepted findings, which go un-re-audited), `-Planted` the defect count (default
8), `-Ref` the commit (default `origin/work/dark-factory`), `-DryRun` prints the plan. It
refuses inside a factory process and while a shift runs; `-AlongsideShift` runs it anyway,
sharing the Claude budget, since `-Continuous` shifts leave no gap. It writes findings and a
scorecard on the `audit` branch and opens its pull request, which it never merges.

Cadence: on demand, before each roadmap-milestone merge to `master`, and after changes to
`RunDarkFactory.ps1`. `Audit\Tools\Test-AuditDue.ps1` says when one is due - also when
accepted findings wait on a re-audit (`reaudit-pending:<n>`), on a task no lane will take
(`interactive-stuck:<n>`) or on the audit that closes them (`close-pending:<n>`); a shift's end announces it, and holds a milestone's merge until the
audit has run (BL-1022).

Findings are `Audit/Findings/AF-####-*.md`, arriving `proposed`. Only Stewart sets
`accepted` or `rejected`, with one standing exception (Stewart, 2026-11-02: "standing accept",
for the run-up to a third-party handoff review): an interactive session sets every `proposed`
finding `accepted` on his behalf, with the reason "Accepted under Stewart's standing accept of
2026-11-02.", files its tasks and reports what it accepted; rejecting one is still his alone; `Audit/Triage.md` and `Audit\Tools\New-TasksFromAcceptedFindings.ps1`
turn accepted ones into lane-eligible Curl tasks, and a `Re-fix` task when a re-audit finds
one still reproducing after its tasks are Done. A finding closes only on evidence, never
because its task reached Done (ADR-0422): its own auditor's re-audit says it no longer
reproduces and the audit run's own rerun of its mechanical reproduction on the clean commit
agrees (whatever the auditor's reliability), or, with no mechanical answer, that auditor is
reliable or says so on two audits running. The one exception is a finding about one past
run's cost (key ending `:cost-outlier`): history cannot change, so it is never re-audited and
no `Re-fix` task is filed for it; the first audit after all its tasks are Done closes it as
`task-done-historical` (Stewart, 2026-10-14). Duplicates close as `duplicate`, and Stewart alone
may close an accepted finding himself (`closed-how: stewart`); the scorecard lists findings
stuck open after more than 3 audits. Re-audit verdicts that overlap a planted defect are set
aside.
