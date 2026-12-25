# ADR-1794 — The OpenLDAP dialect writes base64 for the same values as WinLDAP

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7152
- Amends ADR-1242 and ADR-0166.
- Decided by Claude under Stewart's delegation.

## Context

`LdapEntryFormatter` let the OpenLDAP dialect print tab, line feed, vertical tab, form feed and
carriage return raw, and a leading `:` or `<`, as measured against curl 8.18.0. A value holding
line breaks could so forge whole entries in the output (fitness finding STD-601).

BL-7152 measured curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenLDAP 2.7.2) against slapd
2.6: the finding's forged value, `:colon`, `<lt`, tab, CR, LF, CR LF, vertical tab, form feed,
`0x7F`, non-ASCII, `0x01`, ESC and leading or trailing blanks are all written as `::` base64, and
so is a DN holding a line feed or a tab; `a:b<` and `plain` stay as they are.

## Decision

Both dialects apply the one rule of ADR-1242 to values and DNs. The dialects still differ in the
rest of the formatting (empty values, attributes without values, blank lines, attribute names).

## Consequences

Curl on Linux and macOS no longer matches curl 8.18.0 for these values; it matches 8.24.0, the
target (ADR-1641).
