# ADR-2003 — A certificate chain is still judged under `-k`

- **Status:** Accepted
- **Date:** 2026-12-27
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions").

## Context

BL-7457 found that on Windows, at 100% CPU with 8 HTTP/3 requests at once, `X509Chain.Build` and the judging after it take 0.5
to 5.7 s, so some `-k -m 5` requests end with exit 28 where curl 8.24.0, which builds no chain under `-k`, succeeds. No reply
is lost.

Under `-k` the chain decides what is reported, not whether the transfer goes on: the verify result that `-v`, a trace,
`%{ssl_verify_result}`, the libcurl and API information calls and a stored TLS session give. `--pinnedpubkey`, `--cert-status`
and the host name (when `CURLOPT_SSL_VERIFYHOST` asks) still refuse under `-k`, from the certificates the server sent.

The chain build under `-k` fetches nothing: revocation is not checked and certificate downloads are disabled
(`ServerCertificateVerification.ReadTrustAnchors`). Checked on loopback with a leaf naming AIA, OCSP and CRL addresses: a
listener on them got no connection from `curl -k` over HTTPS, nor from `X509Chain.Build` with that policy, and got one from the
build once downloads were allowed. Windows's own update of its root store was not checked.

## Decision

The chain is judged under `-k` as before.

- **Judging only when something asks** needs the verdict deferred. Every handshake reports it at once
  (`ITransferEvents.ReportCertificateVerifyResult`), and the recorders keep it before they know what `--write-out` will ask,
  so either that contract and every forwarder of it changes, or the host tells the network layer in advance that nobody will
  ask. That prediction has to cover `-v`, traces, `--write-out` (also from a file), `--ssl-sessions`, connections reused by a
  later `--next` group, libcurl and the API. One missed reader prints or stores a wrong certificate verdict.
- **It would not cover HTTPS over TCP**, where .NET's `SslStream` builds the chain itself before Curl's callback runs, so the
  default `-k` route on Windows would keep the cost.
- **Judging beside the handshake** does not help: the result is reported when the handshake ends, so the transfer waits just
  as long.
- **A cheaper build** was not found: with `X509ChainTrustMode.CustomRootTrust` each build took about 0.7 s under load, and the
  result would differ for a certificate the system trusts.

## Consequences

On a heavily loaded Windows computer a short `-m` can end a `-k` request that curl completes. Removing that risks a wrong
certificate verdict and would remove it only over HTTP/3 and the hand-built TLS route. Should the verdict come to be asked for
rather than reported, this decision can be taken again.
