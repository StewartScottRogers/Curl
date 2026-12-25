# ADR-1666: The OpenSSL build refuses a failing chain before a host name mismatch

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6918; completes ADR-1661, whose last Decision bullet left the precedence of a chain refusal over a name mismatch to this task, and supersedes ADR-1372 for a chain OpenSSL verifies inside the handshake
- Decided by Claude under Stewart's delegation.

## Context

curl 8.23.0's OpenSSL build judged the chain after the handshake, so its own host name check (`ossl_verifyhost`) came first
(ADR-1372, BL-5926). curl 8.24.0 sets `SSL_VERIFY_PEER` (ADR-1661), so OpenSSL refuses a failing chain inside the
handshake, before any name check runs. Measured with curl 8.24.0 (`curlimages/curl:8.24.0`, 2026-12-19), a self-signed
server chain reached under a host name its certificate does not carry (`--connect-to mismatch.example:443:self-signed.badssl.com:443`):
`curl: (60) SSL certificate problem: unable to get local issuer certificate`, `%{ssl_verify_result}` 20, not the name's
`SSL: no alternative certificate subject name matches ...`, which a name mismatch on a chain that verifies still ends
with. The task's own 2026-12-18 measurements (unrelated `--cacert`, expired leaf) agree.

## Decision

- In `ServerCertificateVerification.WithTheNameCheckCurlRuns`, for the OpenSSL build that verifies the chain inside the
  handshake (`VerifiesChainInHandshake`: not `-k`), a chain error drops the name mismatch from the errors judged. The
  refusal, the verify result (not `X509_V_ERR_UNSPECIFIED`) and `HostNameMismatched` are then the chain's, the message is
  `SSL certificate problem: <reason>` and the hand-built client refuses with the chain's alert inside the handshake.
- A name mismatch on a chain that verifies, `-k` with a host name check, and the whole Schannel build (name first, as
  ADR-0504 and BL-5031 measured) are unchanged. `VerifyPeer`, the bare judgement, shares the order but keeps the
  `SSL certificate OpenSSL verify result: ... (<code>)` text.

## Consequences

- A rejected `--cacert` or `--capath` certificate and an unsuitable purpose, now ranked as chain refusals, outrank a
  name mismatch too in this build.
