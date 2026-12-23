# ADR-1661: The OpenSSL build refuses an unverified server chain inside the handshake

- Status: Accepted
- Date: 2026-12-18
- Task: BL-6880 (fitness finding STD-471); supersedes, for a chain that fails verification, the post-handshake
  refusal of BL-6710 (STD-401, STD-449) and the in-handshake trace lines of ADR-0371
- Decided by Claude under Stewart's delegation.
- Amended by: ADR-1676 (BL-6974): the client-certificate row below holds under `-k` too.

## Context

curl 8.23.0's OpenSSL build set `SSL_VERIFY_NONE`, finished every handshake and then judged the chain in
`Curl_ossl_check_peer_cert`, failing with `SSL certificate OpenSSL verify result: <reason> (<code>)`. curl 8.24.0
sets `SSL_VERIFY_PEER` whenever it verifies the peer (`lib/vtls/openssl.c`, `SSL_CTX_set_verify(..., verifypeer ?
SSL_VERIFY_PEER : SSL_VERIFY_NONE, ...)`), so OpenSSL refuses a failing chain when the server's Certificate message
arrives, sends the alert `ssl_x509err2alert` names for the verify result, and curl words the failure from
`ossl_connect_step2`: `SSL certificate problem: <reason>`.

Measured on 2026-12-18 with curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1) against
`openssl s_server -verify 1 -cert_chain int.pem -CAfile root.pem`, TLS 1.3 and TLS 1.2:

| Case | Alert sent after the server's Certificate | Message | `%{ssl_verify_result}` |
|---|---|---|---|
| `--cacert` an unrelated CA, with and without `--cert` | `unknown CA (560)` | `SSL certificate problem: unable to get local issuer certificate` | 20 |
| expired leaf | `certificate expired (557)` | `SSL certificate problem: certificate has expired` | 10 |
| revoked leaf with `--crlfile` | `certificate revoked (556)` | `SSL certificate problem: certificate revoked` | 23 |
| leaf for client authentication only | `unsupported certificate (555)` | `SSL certificate problem: unsuitable certificate purpose` | 26 |
| unrelated CA and a name mismatch | `unknown CA (560)` | the chain's refusal, not the name's | 20 |
| unrelated CA, server requires a client certificate (`-Verify 1`) | `unknown CA (560)` | the chain's refusal, exit 60 | 20 |

The server never receives the client certificate, `-v` prints no `CERT verify`, `Finished`, `SSL connection using`,
`Server certificate:` or `OpenSSL verify result` line, and the run ends exit 60. A name mismatch on a chain that
verifies, a wrong `--pinnedpubkey` (exit 90) and `-k` are unchanged: they are curl's own checks after the handshake.

The port finished the handshake and sent its client certificate first: `SslStream` on Linux judges the chain only
once its handshake is over, and the hand-built client held every OpenSSL-build refusal back (BL-6710).

## Decision

- `ServerCertificateVerification.Judge` words a chain refusal of the OpenSSL build, when it verifies the peer
  (`VerifiesChainInHandshake`: not `-k`), as `SSL certificate problem: <reason>`, OpenSSL's verify-result text
  without its code; a name or pin refusal keeps its own text. `VerifyPeer`, the bare judgement, keeps the old text.
- The hand-built client refuses such a chain at once, inside the handshake, with `OpenSslVerifyAlert`'s alert for
  the verify result (OpenSSL's `ssl_x509err2alert` table), so it never sends its Certificate, CertificateVerify or
  Finished. The `-v` trace shows the sent alert right after the server's Certificate, at the negotiated version and
  with no line for the header of its record, and the failed handshake reports nothing negotiated.
- A verified OpenSSL-build connection that carries a client certificate (`--cert`, or its blob) runs on the
  hand-built client (a new row of ADR-0140's routing table), because `SslStream` on Linux would send the
  certificate before it judges the chain. Without a client certificate `SslStream` keeps the connection; its
  refusal carries the new text, and when the server ends the handshake for want of a client certificate after the
  chain was refused, the chain's refusal stands (exit 60, verify result 20) rather than the server's alert.
- The precedence of a chain refusal over a name mismatch is not changed here: the port still names the mismatch
  for such a chain (ADR-1372's order), which BL-6918 brings to curl 8.24.0's order.

## Consequences

- No client certificate reaches a server whose chain fails verification, whichever TLS client runs.
- Every exit 60 chain refusal of the OpenSSL build reads `SSL certificate problem: ...`, matching curl 8.24.0 for
  HTTPS, an HTTPS proxy, LDAPS and the STARTTLS protocols alike.
- `SslStream` without a client certificate still finishes the handshake before refusing, so the server sees no
  `unknown_ca` alert there; only the bytes on the wire differ, not curl's output.
