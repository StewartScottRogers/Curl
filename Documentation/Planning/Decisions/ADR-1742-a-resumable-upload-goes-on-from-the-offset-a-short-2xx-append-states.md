# ADR-1742: A resumable upload goes on from the offset a short 2xx append states

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7022 (fitness finding EXT-240)

Decided by Claude under Stewart's delegation.

## Context

tus 1.0 ("PATCH") has the server answer a `PATCH` with 204 and the new `Upload-Offset`, which may be short of what was
sent; draft-ietf-httpbis-resumable-upload also lets it answer `Upload-Complete: ?0`. The upload took any 2xx as
complete, so it exited 0 with part of the content stored.

## Decision

- A 2xx append stating an `Upload-Offset` past the append's own start and short of the upload's length is followed by an
  append from that offset. The offset advances each time, so this ends; it does not count against the resumptions.
- A 2xx append that otherwise leaves the upload short (an offset short of the length that did not advance, or
  `Upload-Complete: ?0`) ends with exit 22 and ADR-1685's message.
- A 2xx append stating neither is complete, as before: there is nothing to judge it by.

## Consequences

This closes the point ADR-1685 left open. An `Upload-Complete: ?0` without an advancing offset is not followed by offset
retrieval: the server has just answered and given no place to go on from.
