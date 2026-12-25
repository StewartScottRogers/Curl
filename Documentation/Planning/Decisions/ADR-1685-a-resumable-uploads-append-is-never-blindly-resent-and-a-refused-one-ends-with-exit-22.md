# ADR-1685: A resumable upload's append is never blindly resent, and a refused one ends with exit 22

- Status: Accepted
- Date: 2026-12-22
- Task: BL-6986 (fitness finding EXT-233)

Decided by Claude under Stewart's delegation.

## Context

curl's handler sends a request again on a new connection when a reused one dies before any response byte (ADR-1564).
A resumable upload's `PATCH` goes out on the connection its creation used, so a connection broken after the server
stored part of the content had the `PATCH` sent again with the old `Upload-Offset`. tus 1.0 ("PATCH") and
draft-ietf-httpbis-resumable-upload ("Upload Append") answer that with `409`, which became the transfer's response:
exit 0 with an incomplete upload.

## Decision

- `HttpRequestOptions.ResendsOnDeadReusedConnection` (default `true`, curl's behaviour) lets a caller of curl's handler
  forbid that resend. The resumable upload sets it to `false` on every request with content. The break then reaches the
  upload, which retrieves the offset with `HEAD` and appends from it (ADR-1103).
- An append answered `409` is also followed by offset retrieval, counted against the same resumptions: the server may
  have stored more of a broken append after it answered `HEAD`.
- Once an upload resource exists, an append or offset retrieval whose final answer is not 2xx ends with exit 22 and
  `The upload is incomplete: the server answered <method> with <status>.`, with or without `-f`. The response is
  written and reported as before; with `-f` and a status of 400 or more, curl's own message and silence stay.

## Consequences

This amends ADR-1103's "Outcome" for the append and offset retrieval. A refused `OPTIONS` or creation is unchanged:
no upload resource holds part of the content, and the response is the transfer's as curl gives a refused upload's.
(ADR-1743 since made a refused creation exit 22 too.)
A 2xx append that states an offset short of the length is EXT-240 (BL-7022), not decided here.
