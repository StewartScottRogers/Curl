---
description: List GitHub Actions runs for the current branch and diagnose any failure.
---
Run this yourself; do not delegate it.

1. `gh run list --branch <current branch> --limit 10` - one line per run, with conclusion and when
   it ran. If nothing failed, report that and stop.
2. For the most recent failure, save the log to a file in the temporary directory and search it,
   rather than printing it, because it can be very long: `gh run view <id> --log-failed`, then
   search for `error`, `Failed ` and `##[error]`, and read only the lines around the first real one.
3. Report the failing step, that error line and the likely cause. Say whether the failure is in the
   build, the fast tests, the integration tests, the quality gates or the formatting check, and name
   the local command that reproduces it.

Rerun nothing unless asked.
