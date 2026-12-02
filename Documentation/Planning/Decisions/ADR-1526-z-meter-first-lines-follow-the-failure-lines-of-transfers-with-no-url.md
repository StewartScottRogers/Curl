# ADR-1526: A `-Z` run's meter draws its first lines after the failure lines of its first batch's transfers with no URL

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6183).

## Context

BL-6172 measured curl 8.22.0 with `-Z --etag-save nodir/x '<url>/{a,a2}' --next -o o <url>/b --next <url>/d`: both
`curl: (3) No URL set` lines come before the meter's header. curl draws the meter from the loop that follows adding
and performing its first transfers once, so a transfer that fails at once reports first. Curl drew the header and a
first status line as the taken transfer started.

## Decision

While the first batch holds transfers with no URL, `ParallelRun.HoldMeterUntilFirstBatchStarted` holds the meter
back (`ParallelProgressMeter.IsHeldUntilRunLoop`); `StartHeldAsync` releases it with `DrawFromRunLoop` once the
held transfers have started, and `EndAsync` releases it too. Runs without such transfers draw as before.

## Consequences

Final `Xfers` is unchanged. Pinned by `CurlCommandRunnerParallelMeterFirstDrawTests`.
