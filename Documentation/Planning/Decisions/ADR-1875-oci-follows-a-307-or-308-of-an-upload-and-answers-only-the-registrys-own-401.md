# ADR-1875: `oci://` follows a 307 or 308 of an upload, and answers only the registry's own 401

- Status: Accepted; amends ADR-1097
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7181, EXT-284)

## Context

A registry that keeps its blobs in object storage answers a blob `HEAD` with a redirect there, which a push took as a
failure (exit 22). The same registry may redirect the upload. A push also answered a 401 from any URL, so an upload
`Location` on another origin could name a token realm and be sent `-u`'s credentials.

## Decision

- A push follows the `HEAD`'s redirect (301, 302, 303, 307, 308), as a pull does.
- A push follows a 307 or 308 of its `POST` or `PUT`, with the same method, body and `Content-Type`, and resolves a
  relative upload `Location` against the URL that answered. A 301, 302 or 303 of an upload stays a failure: it may turn
  the request into a `GET`.
- `--max-redirs` and `--proto-redir` bound them, per request.
- The token goes only to the registry's own origin (ADR-1762). `-u`'s credentials go only to the token realm, and a push
  asks for a token only when the 401 comes from the registry's origin. The token would not be sent to another origin, so
  answering its 401 could only hand `-u` to a realm it names.

## Consequences

- A blob redirected to storage goes there without the token or `-u`; a presigned URL carries its own authority.
- An upload `Location` on another origin that answers 401 fails with exit 67 at once.
