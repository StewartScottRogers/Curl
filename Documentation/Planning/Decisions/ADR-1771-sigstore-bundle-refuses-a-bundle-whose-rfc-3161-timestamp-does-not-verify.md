# ADR-1771 — `--sigstore-bundle` refuses a bundle whose RFC 3161 timestamp does not verify

- **Status:** Accepted (changes ADR-1696)
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7125.

## Context

ADR-1696 dropped an RFC 3161 timestamp it could not verify, and went on when a signed entry timestamp dated the
signature. The Sigstore client specification (section 4.2.1) says a verifier that uses a timestamping service MUST abort
instead. sigstore-conformance's `intoto-tsa-timestamp-outside-cert-validity_fail` was accepted for that reason: its
timestamp, long after the certificate expired, was dropped.

Dropping also hid a fault. The valid `intoto-with-custom-trust-root` has the same timestamp authority, whose certificate gives
its own subject key identifier as its authority key identifier. Measured: Windows then takes the certificate for
self-signed, builds a chain of one and reports an untrusted root, although the issuer is there and its signature is good.

## Decision

- **Every RFC 3161 timestamp in the bundle must verify** when the trusted root lists a timestamp authority, or the
  transfer fails with exit 60. It must be over the bundle's signature and by an authority that was trusted at its time.
  A signed entry timestamp does not make up for a bad one.
- **A trusted root that lists no timestamp authority uses no timestamps,** the built-in one included, and ignores those in
  the bundle: public bundles carry both kinds, and with `--sigstore-root` alone there is no authority to check them with.
  Such a bundle still needs a trusted log's signed entry timestamp.
- **A certificate the trusted root itself lists is linked to its issuer by hand** when the operating system finds no chain:
  the issuer must be listed too, be a certificate authority that may sign certificates, have the right name and have
  signed it with SHA-256, SHA-384 or SHA-512, and the certificate must be in its lifetime and name the extended key usage.
  The operating system still judges the issuer's own chain. A certificate that only a token or bundle carries never
  gets this check, so it adds no trust the trusted root does not state.
