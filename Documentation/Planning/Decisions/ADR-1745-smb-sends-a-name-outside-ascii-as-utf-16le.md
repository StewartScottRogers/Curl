# ADR-1745 — `smb` and `smbs` send a share or file name outside ASCII as UTF-16LE

- **Status:** Accepted
- **Date:** 2026-12-22
- **Amends:** ADR-0200 (curl's byte strings in tree connect and open)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7034.

## Context

curl 8.21.0 sends the URL's decoded bytes with no `SMB_FLAGS2_UNICODE`, so a server reads
them in its OEM code page: a UTF-8 name outside ASCII is not found, and an upload creates a
garbled name (fitness finding EXT-251). SMB is an extended protocol since ADR-1528, judged
against MS-CIFS and not against curl.

## Decision

When the negotiate response offers `CAP_UNICODE` and a share or file name is valid UTF-8
with a byte outside ASCII:

- the session setup declares `CAP_UNICODE`;
- the tree connect (for the share) or the open (for the file path) sets
  `SMB_FLAGS2_UNICODE` and sends the string as UTF-16LE, after one pad byte that puts it on
  an even offset from the SMB header. The open's name length counts the UTF-16LE bytes.

Every other message and name is sent as before, so a transfer of ASCII names puts curl's
bytes on the wire. A name that is not UTF-8, or a server without `CAP_UNICODE`, gets the
decoded bytes. The user and domain are unchanged.

## Why

The flag is per message in MS-CIFS, so only a message that needs Unicode changes.
