# ADR-1733: a SASL challenge of `=` cancels the exchange

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (BL-7021, STD-548). Amends ADR-0133's BL-774 amendment.

## Context

SMTP, IMAP and POP3 read any non-base64 challenge starting with `=` as empty, so CRAM-MD5 answered `334 =` with the
HMAC of an empty message: a fixed value open to offline guessing of the password. Measured with `Record-CurlExchange.ps1
-Smtp` on curl 8.23.0 (Windows, Schannel) on 2026-12-22: `334 =` and `334 =!!` to `AUTH CRAM-MD5` get `*` and exit 67
`Authentication cancelled`. curl 8.24.0's `get_server_message` (`lib/curl_sasl.c`) reads only empty text as an empty
challenge and base64-decodes everything else.

## Decision

Match curl: for a mechanism that reads its challenge (CRAM-MD5 and DIGEST-MD5's first, every GSSAPI one), text starting
`=` is a bad challenge and cancels with `*`, after which the next offered mechanism is tried. Mechanisms that ignore
their challenge are unchanged.
