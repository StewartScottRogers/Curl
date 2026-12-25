# ADR-1804: Under -k no build fetches a certificate while it builds a chain (BL-7213)

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation. Amends ADR-1296 and ADR-1709.

## Context

`SslStream` builds a certificate chain in every client handshake, even when its verdict is ignored. Under `-k` the
Schannel build gave it no chain policy, so Windows fetched the issuer a server's certificate names
(`authorityInfoAccess`) when the server had not sent it. The fetch runs synchronously on the handshake's thread, and
neither `-m` nor `--connect-timeout` can end it.

Measured on Windows 11 on 2026-12-23 against a loopback FTPS server whose certificate names an issuer URL on a
listener that accepts and never answers:

| Command | Curl 0.4.0-preview.30 | curl 8.24.0 (LibreSSL) | curl 8.23.0 (Schannel) |
| --- | --- | --- | --- |
| `-k -m 2` | exit 28 after 18.3 s, fetch made | exit 28 after 2.1 s, no fetch | exit 28 after 2.1 s, no fetch |
| `-k --connect-timeout 2 -m 20` | exit 28 after 16.0 s, fetch made | exit 28 after 2.1 s, no fetch | not measured |
| `-m 2` | exit 60 after 15.9 s, fetch made | exit 28, no fetch | exit 60 after 15.6 s, fetch made |

## Decision

1. Under `-k` both builds use a chain policy with `RevocationMode.NoCheck` and `DisableCertificateDownloads`. On Windows
   .NET turns the latter into `CERT_CHAIN_DISABLE_AIA` and `CERT_CHAIN_DISABLE_AUTH_ROOT_AUTO_UPDATE`, so no root is
   fetched from Windows Update either.
2. Without `-k` the Schannel build still fetches, past `-m` too, because curl's Schannel build does the same.
3. The conformance harness's TLS stand-in creates its certificate context offline, so its end fetches nothing.

## Consequences

- A `-k` transfer to a server with an incomplete chain no longer waits on a third host, nor tells that host of it.
- The Schannel build still judges no certificate at the server's client-certificate request under `-k`
  (`ServerCertificateVerification.JudgesCertificateOnClientCertificateRequest`).
