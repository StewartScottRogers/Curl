# ADR-1782: --mldsa-verify looks up a root the server left out in the transfer's trusted certificates

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7035)
- Amends: [ADR-1126](ADR-1126-mldsa-verify-requires-and-verifies-ml-dsa-certificate-signatures.md), "Anchors in the trust store"

## Context

ADR-1126 refused an ML-DSA signature whose issuer the server did not send. RFC 8446 section 4.4.2 lets a server leave its root out, and most do,
so the option refused a normal chain that curl's own verification had accepted (EXT-254).

## Decision

- When the last certificate the server sent is signed with ML-DSA and is not self-issued, its issuer is looked up among the certificates the
  transfer trusts: those of `--cacert`, or without it the system's store and `--capath`.
- Only a self-issued certificate counts, a root, whose subject is that issuer name. When several share the name, one whose key verifies the
  signature is enough. The key and signature rules are ADR-1126's.
- Under `-k` nothing is trusted, and a trust file that cannot be read gives nothing. Both refuse the chain, exit 60.
- `TrustedCertificates` in `Curl.Networking` does the lookup, so the option reads trust as the connection does. The extension therefore
  references `Curl.Networking.UnitLibrary`, as `Curl.Extension.Dane` does.

## Consequences

- An intermediate that only the trust file holds does not link the chain, with or without its root there: a server that leaves its intermediates
  out is still refused.
- A trust blob a program sets through `Curl.Api` is not among the options an extension is given, so a root in it is not found and the chain is
  refused.
- On Windows, Schannel fails an ML-DSA handshake with exit 35 before the option is asked, as before.
