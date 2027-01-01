# ADR-2046 — Curl.Api runs a transfer's callbacks on the thread that raises them

- Status: Accepted
- Date: 2027-01-01
- Task: BL-7695
- Decided by Claude under Stewart's delegation.

## Context

A multi handle runs every callback on the thread calling `curl_multi_perform`, as libcurl's contract says
(CGR-033, ADR-0901): a transfer on another thread queues the callback and blocks until the next perform runs
it. `Curl.Api` drives every transfer on one multi handle (ADR-0644) and always sets a progress callback, so
its transfers blocked thread pool threads on a driver loop that itself needs a pool thread, the progress ones
while holding the progress lock, which then blocks further pool threads. A `--segments` download runs several
such transfers at once. With 3 processors on a loaded Windows machine, single hops of one download waited up
to 4.5 s. Surly's recipe, such a download with the server in the same process, hung for 300 s on macOS in 4
runs. No permanent deadlock was found by reading or measuring, so that this explains the hang is not proven.

## Decision

`MultiOptions.CallbacksRunWhereRaised`, which is not a `CURLMOPT_` option: every callback runs at once on the
thread that raises it, one at a time across the handle, and none is queued. `Curl.Api` sets it. `Libcurl` and
the default keep libcurl's behaviour.

## Consequences

- No `Curl.Api` transfer thread waits for the driver loop. A callback waits only for another callback that is
  already running, which needs no thread to finish.
- `CurlRequest`'s callbacks and `IProgress<CurlTransferProgress>` are still called one at a time, but not
  always on the driver loop's thread, which the API never let a caller identify.
- `Libcurl` applications that use a multi handle are unchanged.
