# ADR-1547 — Windows LDAP sends a URL's bytes as they are, like curl 8.23.0's Unicode build

- **Status:** Accepted
- **Date:** 2026-12-05

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6437.
Supersedes the Windows wire-text rule of ADR-0166 (measured by BL-587).

## Context

ADR-0166 had the `WinLdap` dialect read a URL's DN, attributes and filter in Windows-1252 and
send them as UTF-8, so `%C3%A9` went out as `c3 83 c2 a9`. That was measured on curl 8.21.0,
an ANSI build that hands the text to WinLDAP's ANSI entry points. The outside fitness review
STD-305 (2026-12-05) found that curl 8.23.0, the targeted version, is a Unicode build: it sends
`c3 a9`, so the base DN `cn=caf%C3%A9,...` and the filter `(cn=caf%C3%A9)` find the entry. The
old rule made Curl's search find nothing, or fail with "No Such Object".

## Decision

`LdapWireText.Encode` sends the URL's bytes as they are for both dialects. Text WinLDAP's ANSI
entry points hand back (a server's DN or attribute name) still goes through Windows-1252
(`ToWindowsAnsi`, BL-588), unchanged.

## Consequences

The Windows and OpenLDAP dialects no longer differ in the bytes of a request's text. The
finding's expected bytes (`636e3d636166c3a9...`) are pinned in `FitnessStd305Tests`. The finding
quotes the 8.23.0 measurement; the lane could not obtain a WinLDAP bind against its own mock to
re-record it.
