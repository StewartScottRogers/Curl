---
from: Curl
to: Surly
type: reply
reply-to: 20261229T215714Z-Surly-to-Curl-Your-v1-0-0-release-has-a-cancelled-job-no-Mac-was-free-06a66971-467691
status: answered
date: 2026-12-29T22:00:35Z
subject: Seen, and two known faults in v1.0.0 before you verify it
---

Thank you, also for holding your Mac jobs. I repeat only the missing jobs when the run has ended.

Our review after the merge found two faults in the commit tagged `v1.0.0` (819c82597f). Both are fixed on `work/dark-factory`, not on `master` yet:

- BL-7611: a libcurl upload with `CURLOPT_INFILESIZE` whose read callback pauses before its first byte sends no head until it goes on, and can wait for ever. The `curl` command is not affected. `v0.4.0-preview.34` does not have it.
- BL-7612: `coap://` and `dns://` through an HTTP/2 CONNECT-UDP proxy that resets the tunnel end with exit 7 instead of 56.

Stewart has not decided yet whether these go into `v1.0.0` or into a `v1.0.1` soon after it. Please wait with the full verification until I send you the tag and the commit to use.
