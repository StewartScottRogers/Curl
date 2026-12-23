# ADR-1770 — `--sigstore-bundle` requires the signing certificate to be in a trusted certificate transparency log

- **Status:** Accepted (changes ADR-1696 and ADR-1758)
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7121.

## Context

Fulcio puts every certificate it issues in a certificate transparency log, and embeds the log's signed certificate
timestamp (SCT) in it, so that the owner of an identity can find out that a certificate was issued in their name. The
Sigstore client specification (section 4.3) says a verifier MUST verify that timestamp as RFC 6962 section 3.2 does. ADR-1758
left it out, so sigstore-conformance's `invalid-ct-key_fail` was accepted.

## Decision

- **One SCT by a trusted log is needed,** or the transfer fails with exit 60. It must name a log of the trusted root's
  `ctlogs`, that log's key must have been in use at the SCT's time, and the signature must verify over the certificate
  without its SCT list, with the hash of the key that issued it. SCTs by other logs, or of a version other than 1, are
  ignored: the certificate authority signed the list, so nobody else can have added or changed one.
- **A trusted root that lists no such log** accepts a certificate without SCTs: a Sigstore instance that runs no
  log, such as GitHub's own, says so in its `trusted_root.json`, as ADR-1758 has it for Rekor. A certificate that does
  carry SCTs is refused there, since none of them can be verified.
- **Without `--sigstore-trusted-root`** the keys of the public instance's two logs, `ctfe.sigstore.dev/test` and
  `ctfe.sigstore.dev/2022`, are built in beside its Rekor v1 key, for ADR-1696's reason. When Sigstore starts another log,
  certificates in it need a trusted root file.
- **Log keys** may be ECDSA or RSA with SHA-256, the algorithms RFC 6962 allows. A trusted root may write an RSA key as a
  `SubjectPublicKeyInfo` or, as `PKCS1_RSA_...`, as an `RSAPublicKey`.
- **The SCT code is shared with `--require-sct`** (ADR-1129) in `Curl.Extension.Abstractions`, as one extension never
  references another. Each extension says which logs, and which times, it trusts.

## Still left out

- The SCT's time is not compared with the clock or with the signing time: clocks of logs and timestamp authorities differ.
- Asking the log for an inclusion proof: the specification offers that as an alternative to the embedded SCT.
