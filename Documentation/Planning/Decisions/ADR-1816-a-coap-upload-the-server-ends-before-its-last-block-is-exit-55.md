# ADR-1816 — A CoAP upload the server ends before its last block is exit 55

- **Status:** Accepted
- **Date:** 2026-12-23

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7162.

## Context

ADR-1057 went on to the next Block1 block only after 2.31 Continue, and took any other response as the final
one. A stateless server (RFC 7959 section 2.3) answers each block 2.04 with a Block1 option whose M is unset
and expects the rest, so an upload stopped after 1024 bytes with exit 0 (fitness finding EXT-277).

## Decision

- The next block goes out after 2.31 Continue, or after another 2.xx whose Block1 names the number of the
  block just sent.
- Any other answer before the last block ends the upload: 2.xx without that Block1, or 4.xx or 5.xx. It is
  written and reported (`-i`, `%{response_code}`) as a final response, and the transfer fails with exit 55
  (`CURLE_SEND_ERROR`), `CoAP server answered C.DD after N of M bytes: the upload is incomplete`.
- Under `-f` and `--fail-with-body` a 4.xx or 5.xx keeps exit 22 (ADR-1047).

## Consequences

A 4.xx or 5.xx that refuses a block-wise upload now ends non-zero, where one that refuses a request sent
whole still ends with exit 0 as an HTTP error status does: only the first leaves part of the payload unsent.
