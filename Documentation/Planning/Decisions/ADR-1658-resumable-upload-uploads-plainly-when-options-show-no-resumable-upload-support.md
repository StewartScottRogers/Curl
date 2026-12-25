# ADR-1658: A resumable upload uploads plainly when OPTIONS show no resumable upload support

- Status: Accepted
- Date: 2026-12-18
- Task: BL-6896 (EXT-215)
- Amends: ADR-1103 (protocol choice), ADR-1428

Decided by Claude under Stewart's delegation.

## Context

The IETF draft's creation request carries no body (ADR-1428). A server that knows no resumable upload takes
`PUT /file` with `Upload-Complete: ?0` and `Content-Length: 0` as an ordinary PUT, replaces the existing file with
an empty one and answers 201 without `Location`; the upload then failed with exit 22 (ADR-1103's 2026-11-13
amendment) after the data was gone (EXT-215, data loss).

## Decision

The hook chooses by the `OPTIONS` response, which it sends before reading the upload: tus 1.0 when it offers
`1.0.0` with `creation`; the IETF draft only when the 2xx response states a valid `Upload-Limit` (the draft's way
for a server to announce support); otherwise it hands the transfer, unchanged, to the rest of curl's transfer
(`next`), which uploads `-T`'s body as it would without `--resumable-upload`. No request that could empty the
resource is sent to a server that shows no support. An `OPTIONS` that is not 2xx, or whose connection breaks (exit 52, 55, 56, 18, 16, 92 or 95), counts as no
support; any other failure, such as a refused connection, would meet the upload too and ends the transfer (BL-7038).

## Consequences

A draft server that never states `Upload-Limit` on `OPTIONS` gets a plain, non-resumable upload. Failing instead
(refusing) was rejected: the plain upload stores the data as the user asked.
