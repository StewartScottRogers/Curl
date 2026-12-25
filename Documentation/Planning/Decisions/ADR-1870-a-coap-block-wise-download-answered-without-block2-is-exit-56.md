# ADR-1870 — A CoAP block-wise download whose later answer has no Block2 is exit 56

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amended by:** [ADR-1864](ADR-1864-a-coap-error-that-carries-block2-is-not-a-block-of-the-download.md) (2026-12-24, BL-7261): an error in place of a block ends the download the same way when it carries Block2.

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7233.

## Context

`CoapBlockwiseTransfer` fetched Block2 blocks for as long as an answer carried Block2. An answer to a later
block request without it ended the loop and was given as the whole response: the blocks already joined were
dropped, and the transfer ended with exit 0 holding only that answer's payload.

## Decision

- Such an answer, a success or an error, ends the download, and the transfer fails with exit 56
  (`CURLE_RECV_ERROR`), `CoAP server answered C.DD without Block2 after N bytes: the download is incomplete`.
- A plain request still writes that answer's payload and reports its response code (`-i`,
  `%{response_code}`), as an upload cut short does (ADR-1816). Under `-f` and `--fail-with-body` a 4.xx or
  5.xx keeps exit 22.
- A notification fetched block by block (RFC 7641) fails with exit 56 and writes nothing of it.
- A success without Block2 is not taken as the whole representation, though it could be one: nothing in the
  message says so, and RFC 7959 gives the later blocks of a Block2 exchange in Block2.

## Consequences

A resource removed between two blocks now ends non-zero rather than with exit 0 and the error text alone.
