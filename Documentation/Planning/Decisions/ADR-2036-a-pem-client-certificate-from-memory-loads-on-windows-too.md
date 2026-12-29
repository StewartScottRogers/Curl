# ADR-2036: A PEM client certificate from memory loads on Windows too

- Status: Accepted
- Date: 2026-12-28
- Task: BL-7584
- Decided by Claude under Stewart's delegation.

## Context

`CURLOPT_SSLCERT_BLOB` gives the client certificate as bytes in memory. Only programs that use `Libcurl` or
`Curl.Api` can set it; the command line cannot. curl 8.24.0's Schannel build refuses a PEM one, read in its
`lib/vtls/schannel.c` and not run:

- with `CURLOPT_SSLCERTTYPE` set to anything but `P12`: exit 58,
  `schannel: certificate format compatibility error for (memory blob)`;
- with no type set, it imports the bytes as PKCS#12, which a PEM file fails with exit 58.

curl's OpenSSL build loads it. Curl loads it on every platform, and
`ClientCertificateSecurityLevelTests.Load_AWeakBlobInTheSchannelBuild_IsNotJudgedByOpenSslsLevel` pins that.

## Decision

Curl keeps loading a PEM client certificate from memory on Windows. A PEM certificate from a file stays as in
the Schannel build: refused with exit 58 and its text (BL-7584 measured both programs).

## Consequences

A program that runs against Curl on Windows can use the same PEM bytes as on Linux and macOS. The one
difference is that a transfer succeeds where curl's Schannel build ends with an error, which no working program
relies on. Refusing it would break programs that work with Curl today.