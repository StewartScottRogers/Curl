# ADR-1768 — `smb` and `smbs` send a user or domain outside ASCII as UTF-16LE

- **Status:** Accepted
- **Date:** 2026-12-22
- **Amends:** ADR-1745 (user and domain unchanged)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7113.

## Context

ADR-1745 left the user and domain of the session setup as UTF-8 bytes without
`SMB_FLAGS2_UNICODE`, so a server reads one outside ASCII in its OEM code page. SMB is an
extended protocol (ADR-1528), judged against MS-CIFS and not against curl.

## Decision

When the negotiate response offers `CAP_UNICODE` and the user or the domain is outside
ASCII, the SMB_COM_SESSION_SETUP_ANDX request sets `SMB_FLAGS2_UNICODE`, declares
`CAP_UNICODE`, and after the two 24-byte responses sends one pad byte, then the user,
domain, operating system and client name as UTF-16LE, each ended by a two-byte NUL.
Otherwise the message is byte for byte what it was.

## Why

The flag covers every string of a message, so the operating system and client name change
with the user and domain. A transfer with ASCII credentials keeps curl's bytes. The
responses are NTLMv1 as before. No server was asked: the layout is from MS-CIFS.
