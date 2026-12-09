# ADR-1561: A request whose reused connection died is sent again up to five times

Status: Accepted. Decided by Claude under Stewart's delegation. Refines the single resend of BL-336 for the targeted curl 8.23.0.

## Context

STD-366 (BL-6552): with `-Z` and several idle connections pooled, a server that drops a request on its Nth use of each connection kills more than one of them. Curl sent the request again once; the resend took the next pooled connection, which was dead too, and the transfer failed with exit 52 or 56. curl 8.23.0 retries on each connection that dies (`Connection died, retrying a fresh connect (retry count: N)`) up to `CONN_MAX_RETRIES`, 5, and finished all 20 transfers in about 40 runs.

## Decision

A request that failed before any response byte on a reused connection is sent again while it has been resent fewer than `MaximumConnectionDeathResends` (5) times, counted on the request plan (`ConnectionDeathResends`) in place of the one-time `SentOnFreshConnection` flag. A resend that fails on a connection opened for it is final as before, since only a reused connection qualifies. The `-v` line counts the retries (`retry count: 2`, ...). Past five resends the last failure is reported.

## Consequences

The transfer completes once any connection answers. The earlier test that pinned a failure after two dead reused connections is replaced by tests for success after three and a give-up after five resends.
