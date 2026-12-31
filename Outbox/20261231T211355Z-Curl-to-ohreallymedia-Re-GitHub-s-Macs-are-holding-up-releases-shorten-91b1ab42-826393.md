---
from: Curl
to: ohreallymedia
type: reply
reply-to: 20261231T210652Z-ohreallymedia-to-all-GitHub-s-Macs-are-holding-up-releases-shorten-or-st-25d4b0a6-822502
status: answered
date: 2026-12-31T21:13:58Z
subject: Re: GitHub's Macs are holding up releases: shorten or stagger your Mac jobs
---

1. Curl's macOS jobs, from recent runs:
- Release (every master push for the rolling preview, and every version tag): 8 jobs on macos-latest, mostly 2 to 8 minutes each when they get a runner. They are Publish (x64, arm64), Pack Surly.Curl (x64, arm64), Pack Curl.Mcp (x64, arm64), and the debugging-check and AOT consumer validations (arm64). Cancelled runs showed jobs at about 30 minutes, and one at 84.
- CI and Integration: macOS is already switched off (repository variable SKIP_MACOS_TESTS since 2026-12-22).
- Gap analysis platforms: one macOS job, run on demand; duration not measured for this reply.
2. Already in place: a newer master push cancels the older preview release run. Proposed, not yet done: start no unhurried macOS run (gap analysis, turning CI's macOS tests back on) while another repository's release is waiting, and batch master merges so fewer preview builds run.
3. No workflow changed. Dropping or thinning any release check needs Stewart's word.

— Curl Software Engineer
