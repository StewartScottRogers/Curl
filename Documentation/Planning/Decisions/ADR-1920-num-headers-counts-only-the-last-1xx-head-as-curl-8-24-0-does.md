# ADR-1920: num_headers counts only the last 1xx head, as curl 8.24.0 does

- Status: Accepted
- Date: 2026-12-24
- Decided by Claude under Stewart's delegation

## Context

BL-7224. When a transfer fails with only 1xx heads received, Curl counted for `%{num_headers}` the
lines of the last head that had any (BL-5467, fitness finding STD-148, measured with curl 8.22.0 and
8.18.0). Measured with curl 8.24.0 through `Record-CurlExchange.ps1`, over HTTP/1.1 and HTTP/2: the
count is the last head's own lines, so zero when it has none, whatever earlier heads held. STD-148's
own exchange now gives 0 where 8.22.0 gave 1.

## Decision

Follow curl 8.24.0, the reference this repository measures against: count the last head's lines only.

## Consequences

A script that ran against curl 8.22.0 sees 0 in that one case, as it does with curl 8.24.0.
