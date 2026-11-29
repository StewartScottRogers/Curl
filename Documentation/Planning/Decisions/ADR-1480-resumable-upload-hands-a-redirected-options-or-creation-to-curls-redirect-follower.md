# ADR-1480: Resumable upload hands a redirected OPTIONS or creation to curl's redirect follower

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6119, fitness finding EXT-131)

## Context

`--resumable-upload -L` did not follow a 307. A redirected `OPTIONS` was read as "no tus", the IETF draft's
creation got the same 307, and the transfer ended with exit 0 having uploaded nothing. ADR-1379 says resumable
requests go through curl's transfer as any other request does, but curl follows redirects above the transfer
hooks, from the result a transfer gives back.

## Decision

With `-L`, a 3xx response naming a target:

- of the `OPTIONS` or creation request is given back as the transfer's result, with the handler's report, so
  curl's redirect follower follows it under `--max-redirs`, `--proto-redir` and its credential rules. The upload
  starts over at the target with a new `OPTIONS`. Its head goes to `-i` and `-D`.
- `OPTIONS` is sent before the upload is read, so its redirect works even for a non-seekable upload.
- of the creation request after a non-seekable upload that cannot be rewound ends with exit 65 (the upload was
  read and cannot be sent again).
- with status 303, which curl follows without the `-T` body, ends with exit 22.
- of an append or offset retrieval ends with exit 22: following it would create a second upload at the target.

Each failure's message says the upload was redirected. Without `-L` nothing changes: the 3xx is the answer.

## Consequences

- `%{num_redirects}`, `-v` and `-i` show a followed resumable upload as they show any followed request.
- A non-seekable upload is no longer read, or spooled, before the `OPTIONS` request is answered.
