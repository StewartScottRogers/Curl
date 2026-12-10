# ADR-1562: Schannel exempts from the broken-digest refusal only a certificate its own key verifies

Status: Accepted. Decided by Claude under Stewart's delegation. Refines BL-6479's fix of STD-326.

## Context

STD-363 (BL-6549): curl's Schannel build refuses, in the handshake, a server that sent a certificate signed over MD5, MD4 or MD2 (exit 35 `SEC_E_INVALID_TOKEN`), but not a self-signed root, whose signature over itself proves nothing. `SchannelBrokenDigestSignature` took every certificate whose subject name equalled its issuer name as such a root, so a server certificate signed over MD5 by an intermediate and given the intermediate's own name as its subject was exempt and accepted. The review measured Windows' curl 8.23.0 refusing it, and accepting a genuinely self-signed MD5 root sent in the chain.

## Decision

A certificate signed over a broken digest is exempt only when it is self-signed: it names itself as its issuer and its own RSA public key verifies its `md5WithRSAEncryption` signature over its `tbsCertificate` (`RSA.VerifyData` with MD5 and PKCS #1 v1.5). A certificate whose key is not RSA, or whose signature is over MD2 or MD4 (no hash in the base class library to verify it with), is never taken as self-signed and is refused. A hand-written MD2 or MD4 was not built for this: a self-signed MD2 or MD4 root is not a case the review or any measurement raised.

## Consequences

`FitnessStd363Tests` pins the review's two cases and the two never-self-signed cases; `FitnessStd326Tests` now signs its MD5-labelled certificates over MD5, so its self-issued MD5 root really verifies under its own key. The repro was not rerun against a live Schannel server here; the verdict is pinned at the verifier.
