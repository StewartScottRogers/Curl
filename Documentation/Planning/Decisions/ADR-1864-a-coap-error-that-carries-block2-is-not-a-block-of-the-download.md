# ADR-1864: A CoAP error that carries Block2 is not a block of the download

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7261
- Decided by Claude under Stewart's delegation (BL-7261)
- Amends [ADR-1870](ADR-1870-a-coap-block-wise-download-answered-without-block2-is-exit-56.md)

## Context

ADR-1870 ends a block-wise download with exit 56 when a later answer has no Block2. An answer that had one was joined
whatever its response code. Measured on 2026-12-24 with a server that answers block 0 with 2.05 and block 1 with 4.04,
both with Block2: curl wrote the first block and the error text as one body and ended with exit 0.

## Decision

- An answer to a later block request whose response class (2.xx, 4.xx, 5.xx) differs from the first answer's ends the
  download, with or without Block2. It is reported as ADR-1870 reports one without: its own payload is written and the
  transfer fails with exit 56, or 22 under `-f` and `--fail-with-body` for an error. The message is
  `CoAP server answered C.DD in place of a block after N bytes: the download is incomplete`.
- The class is checked before the ETag, so an error is named as one rather than as a changed representation.
- An error whose own diagnostic payload comes in blocks from the first answer on is still joined.
