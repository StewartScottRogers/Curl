# ADR-1638: The --otel-endpoint export reads the collector's whole answer, for at most five seconds

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6740). Amends ADR-1134.

Date: 2026-12-13

## Context

The export read the collector's status line and closed the connection with the header fields and body unread. A collector that sent its body a moment later had its write fail on a reset connection, although it had the spans.

## Decision

After the status line the export reads the rest of the answer, by the chunked coding, `Content-Length` or the close, and drops it. Three bounds keep a collector from holding curl up:

- five seconds from the status line, the limit the export of a redirect chain's end already has (BL-5168);
- 1 MiB after the status line;
- the transfer's own cancellation, such as `-m`.

The status alone decides the outcome. A rest that is cut short, stalls, is too long or cannot be framed does not turn an accepted export into a failure.

## Consequences

- A collector that answers with neither a length nor the chunked coding and keeps the connection open, against the request's `Connection: close`, delays the end of curl by five seconds.
