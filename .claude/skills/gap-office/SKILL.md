---
name: gap-office
description: How the gap analysis office works - running RunGapAnalysis, its analysts, GF findings and per-platform scores. Use before running a gap analysis, handling a gap finding, or changing anything under Gap/ or .claude/agents/gap-*. Interactive sessions only.
---
# Operate the gap analysis office

The gap analysis office measures Curl against upstream curl's release data - the targeted
version's tarball (`Gap/Baselines/target.json`) and the matched reference curl - in seven
areas: options, protocols, features, write-out variables, exit codes, environment, and the
behaviour of upstream's `tests/data` cases (ADR-0433; `Gap/README.md` maps the folder).
Every run measures Windows locally and Linux and macOS in `gap-platforms.yml` (curl built
from the tarball with OpenSSL); each platform scores and files findings on its own, a finding
closes only on its own platform, and the headline is the lowest platform's score (ADR-0505).
Seven read-only analysts group each area's gaps by cause: `gap-behaviour` (Opus),
`gap-options` and `gap-environment` (Sonnet), `gap-protocols`, `gap-features`,
`gap-writeout` and `gap-exitcodes` (Haiku).

From a session, run it as a background command without `-NewTab` (Stewart, 2026-12-02: no console windows or herdr
tabs); the `-NewTab` form below is for a person at a terminal. Run it with `Gap\RunGapAnalysis.cmd -NewTab` (in herdr; never with `Start-Process`), or on
Linux and macOS with `Gap/RunGapAnalysis.sh -NewTab` (PowerShell 7, `pwsh`, required; same
arguments), which measures its own platform locally and leaves windows to a Windows run (BL-3928).
Findings are `Gap/Findings/GF-####-*.md` on the `gap` branch, and close only when a later
run re-measures every item as `match` (or `excluded` with a reason), never because a task reached Done. Claude files
their tasks without asking (`Gap/Triage.md`); Stewart may reject any finding. The weekly
`gap-release-watch.yml` records each new curl release's gaps as `scope: newest` findings;
moving the targeted version is an ADR. Dashboard:
<https://stewartscottrogers.github.io/Curl/gaps/>.
