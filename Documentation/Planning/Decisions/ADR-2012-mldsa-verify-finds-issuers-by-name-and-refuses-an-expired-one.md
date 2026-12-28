# ADR-2012 — `--mldsa-verify` finds each issuer by name, in any order, and refuses an issuer out of date

- **Status:** Accepted
- **Date:** 2026-12-27

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7491 (EXT-334). Amends ADR-1126.

## Context

ADR-1126 took the next certificate sent as the issuer, so an extra or out-of-order certificate, which RFC 8446 section
4.4.2 asks a client to handle, was refused though curl accepted the chain.

## Decision

- The path starts at the server's certificate. An issuer is any certificate sent whose subject is the issuer name, or a
  trusted root (ADR-1782); a self-issued certificate may end the path as its own issuer. One path that holds is enough;
  certificates on no path are not judged. Each certificate is walked once, so a loop ends.
- An issuer other than the certificate itself must be within its validity period. curl's verification judges dates on
  the path it builds, but with a free choice of issuer this check could otherwise hold through an expired certificate
  that curl did not use. This also applies under `-k`.
