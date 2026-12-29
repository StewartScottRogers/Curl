# ADR-2034: A client certificate's key stays in memory on Windows, and the hand-built client signs with it

- Status: Accepted
- Date: 2026-12-29
- Task: BL-7586
- Decided by Claude under Stewart's delegation.

## Context

On Windows, .NET saves the private key of a PKCS#12 file it loads in the user's key folder
(`%APPDATA%\Microsoft\Crypto`) and deletes it when the certificate is disposed. Curl loaded the `--cert` and
`--proxy-cert` files that way. Measured by counting file names, one process per case:

- While a transfer with a client certificate was open, Curl had one new key file: with RSA, EC and DSA keys, over TLS 1.2,
  TLS 1.3 and HTTP/3, and for `--proxy-cert`. It was gone once Curl had ended. No process was killed to see what stays
  then; the deletion is Curl's own, so a Curl that is stopped would leave the key behind.
- A PKCS#12 file with a key that belongs to no certificate in it left that key for good.
- Two other builds of curl, 8.24.0 with LibreSSL and Windows' own 8.23.0 (Schannel), had no key file. curl imports with
  `PKCS12_NO_PERSIST_KEY` (`lib/vtls/schannel.c`).

Windows' TLS does not sign with a key that is in memory alone. Measured on Windows 11 build 26300, one process per case,
because `SslStream` keeps a credential for a certificate it has seen before:

| Key | TLS 1.2 | TLS 1.3 |
|---|---|---|
| `SslStream`, RSA or EC, `EphemeralKeySet` | credentials not recognized | credentials not recognized |
| Windows' curl 8.23.0, RSA | exit 35, `SEC_E_ALGORITHM_MISMATCH` | exit 35, `SEC_E_INTERNAL_ERROR` |
| Windows' curl 8.23.0, EC | exit 35, `SEC_E_UNKNOWN_CREDENTIALS` | exit 35, `SEC_E_UNKNOWN_CREDENTIALS` |

curl 8.24.0's Schannel build ends the same way, except that a server which asks for the certificate only after the request,
over TLS 1.2, gets it. ADR-1240 decided that Curl presents the certificate all the same.

## Decision

1. `ClientCertificateLoader` loads a PKCS#12 key with `X509KeyStorageFlags.EphemeralKeySet` on Windows. macOS refuses the
   flag, and Linux writes no file without it, so neither gets it.
2. In the Schannel build `TlsClientRouting` sends a connection whose client certificate comes from a file or from memory to
   the hand-built client, which signs in the process. `SslStreamTlsProvider` hands such a handshake over itself for the
   callers that construct it directly.
3. A certificate of a Windows store (`CurrentUser\MY\<thumbprint>`) keeps using `SslStream`: its key is the user's own, and Curl
   neither copies nor deletes it.

## Consequences

- No key file at any moment in any of the cases above, or in the tests of `Curl.Networking`.
- The check of the server's certificate does not change. Both clients read the same chain policy
  (`ServerCertificateVerification.ReadTrustAnchors`: the Windows trust store, online revocation below the root unless
  `--ssl-no-revoke`) and hand the chain to the same `ServerCertificateVerification.Judge`, which holds `--ssl-revoke-best-effort`,
  `--pinnedpubkey` and `-k`. An untrusted server, a wrong name and a wrong pin end with the same exit code and text as before
  and, where curl gets that far, as curl 8.24.0. A revoked certificate of a publicly trusted server was not measured,
  because tests use this computer only; unit tests hold that part.
- The hand-built client offers the TLS versions and cipher suites of its Schannel profile. It does not read the computer's own TLS
  settings, so where an administrator has turned off a version or a suite in Windows, a transfer with a client certificate from a
  file no longer follows that. The options the hand-built client ran for before already had this. BL-7586
  is therefore held back until the client follows those settings.
- To give the same `-v` lines and texts as before, the hand-built client in the Schannel build now also reports a credential
  handle used again, reports a certificate request after a TLS 1.3 handshake as a renegotiation, names the status Schannel has
  for each alert that ends a read (28 alerts measured with curl 8.24.0), and reads ahead under `-k` over TLS 1.3.
- Three texts are now curl's where they were not: the renegotiation lines for a session ticket of an HTTPS proxy given
  `--proxy-cert`, `Recv failure: Connection was aborted` for a TLS 1.2 server that refuses the certificate under `-k`, and one
  line instead of two for that text under `-v`.
- A DSA certificate is still not presented, as before.
