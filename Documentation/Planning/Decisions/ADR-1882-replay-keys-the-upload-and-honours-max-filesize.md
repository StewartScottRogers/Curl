# ADR-1882: --replay keys the -T upload and honours --max-filesize

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7285 (fitness finding EXT-256)

Decided by Claude under Stewart's delegation.

## Context

The key of an exchange (ADR-1135 section 2) held the `-d` body but not the `-T` data, so `--replay -T u2` was answered
with the response recorded for `u1`, exit 0. A replay also wrote a recorded body however large, ignoring
`--max-filesize`.

## Decision

- The `-T` data is part of the key: its bytes are hashed after the `-d` body. A transfer without `-T` keys as before.
  A `-F` body and the request headers stay outside the key (ADR-1135).
- An upload that cannot seek, such as standard input, is read into memory to be hashed, and that copy is what goes to
  the server. A file is hashed in place, a block at a time.
- A replayed body over `--max-filesize` is exit 63, `Maximum file size exceeded`: the head still goes to `-i` and
  `-D`, and no body byte is written. `-f` on a recorded error status is still exit 22.

## Consequences

A recording made with `-T` before this is not found again and must be recorded anew. `--record` or `--replay` with
`-T -` holds all of standard input in memory, and reads it to its end before the request is sent.
