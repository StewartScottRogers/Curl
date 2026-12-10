# ADR-1588: An IMAP upload with a custom request stores the message, where curl times out

- Status: Accepted
- Date: 2026-12-09
- Decided by Claude under Stewart's delegation (BL-6580, fitness finding STD-388).

## Context

`curl -T m.eml -X FOO imap://host/xbox` (and `-X APPEND`) sends `APPEND xbox (\Seen) {43}`, then
ignores the server's `+` continuation because a custom request is set. curl 8.18, 8.22 and 8.23.0
wait until the timeout: exit 28, `size_upload` 0, the message not stored. Curl answers the `+`,
sends the message and exits 0 with it stored. `Documentation/Reviews/Curl-Gap-Report-2026-10-25.md`
called this "a REF fault" without an ADR recording it.

## Decision

Curl deviates from curl 8.23.0: with `-T`, `-X` does not change the upload. `ImapSession` appends
the message exactly as it does without `-X`. The old review is left as written (reviews are dated
records and are not edited later). `FitnessStd388Tests` pins the behaviour.

## Why

Copying the hang loses the upload and makes the script wait for a timeout; the command's evident
intent is to store the message. No script can depend on a stored-nothing timeout in a useful way.

## Consequences

- A script that relied on the timeout now sees exit 0 and a stored message.
- If upstream stops ignoring `+`, the deviation disappears with no change here.
