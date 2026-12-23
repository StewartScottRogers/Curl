# ADR-1743: A refused resumable upload creation ends with exit 22

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7077

Decided by Claude under Stewart's delegation.

## Context

ADR-1685 made a refused append or offset retrieval exit 22 and left a refused creation as curl gives a refused upload:
exit 0 without `-f`. But curl's plain `-T` sends the content and the server answers about it; a refused creation means
no content was sent at all, so a script reading exit 0 believes a file is stored that the server never received.
`--resumable-upload` is Curl's own extension, so curl's behaviour does not bind it.

## Decision

A creation whose final answer is not 2xx (403, 413, 500, a 3xx not followed) ends with exit 22, with or without `-f`,
and `The upload is incomplete: the server answered <method> with <status>.`. The response is written and reported as
before. With `-f` or `--fail-with-body` and a status of 400 or more, curl's own message stays. A redirect `-L` follows
is followed as before (ADR-1480), and a refused `OPTIONS` still uploads plainly (ADR-1658).

## Consequences

This amends ADR-1685's "a refused `OPTIONS` or creation is unchanged" for the creation.
