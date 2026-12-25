# ADR-1825: an SMB transfer of a file that shrinks fails

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-0200

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7201.

## Context

SMB is an extension (ADR-1528). The fitness review's EXT-283 and EXT-288 showed two things curl 8.21.0's SMB code does, which
Curl copied. A download ends at the first short read, so a remote file truncated during it was reported whole, exit 0. A write
declares the bytes the source should hold even when it holds fewer, so a local file truncated during an upload left the server
waiting for bytes that never came.

## Decision

1. A download whose reads end before the size the open response gave ends with exit 18, `transfer closed with <n> bytes remaining
   to read`, as a short HTTP body does.
2. An upload whose source ends before the size it had ends with exit 26, `client read function EOF fail, only <read>/<needed> of
   needed bytes read`, as curl says for a short upload source. A write request declares only the bytes it carries.
3. Both close the file and disconnect from the tree first.
4. When the server writes fewer bytes than a request carried, the next request reads the source again from the server's count.
   curl carries on from where its last read stopped, so the bytes not written are never sent.

## Consequences

- A truncated download is no longer taken for a whole file. A file that grows during a download is unaffected.
- These are differences from curl 8.21.0's SMB, made because an extension is judged against its specification, not against curl.
