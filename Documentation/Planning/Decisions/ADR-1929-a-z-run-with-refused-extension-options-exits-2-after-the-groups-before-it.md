# ADR-1929: A `-Z` run with refused extension options exits 2 after the groups before it

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7320
- Decided by Claude under Stewart's delegation.
- Completes ADR-1014, which did not say what `-Z` does.

## Context

A refused extension option value, or two extension options claiming one thing, ends a run without `-Z` with
exit 2. Under `-Z` the same lines were written and the run exited 0, because a `-Z` run's exit code comes from
what its transfers recorded and the refused group starts none. Upstream curl has no extension options, so there
is nothing to measure.

## Decision

The refusal is recorded as the `-Z` run's setup failure, so the run exits 2 whatever its transfers end with.
It does not stop the transfers of the groups before the refused one: they are performed, as they are without
`-Z`. No group after the refused one runs.

## Consequences

`ExtensionConnectionHookTests` pins it. A malformed URL glob and a refused `-T` upload keep their own recording.
