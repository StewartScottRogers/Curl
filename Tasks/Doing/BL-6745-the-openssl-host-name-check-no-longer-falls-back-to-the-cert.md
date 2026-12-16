---
id: BL-6745
title: The OpenSSL host name check no longer falls back to the certificate's Common Name
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6741]
touches: [CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHostNameText.cs, CommandLine/Output/Curl.Output.UnitTests, Transfer/Networking]
requirement: none
created: 2026-12-16
completed:
---
# BL-6745 — The OpenSSL host name check no longer falls back to the certificate's Common Name


## Goal

Where Curl matches the OpenSSL build, a certificate with no matching subjectAltName is refused, even
when its Common Name is the host.

## Context

ADR-1641 decision 3. curl 8.24.0's `ossl_verifyhost` (`lib/vtls/openssl.c`) follows RFC 9525 and no
longer reads the Common Name. When no subjectAltName matches, or the certificate has none, it:

- logs ` subjectAltName does not match <hostname|IPv4 address|IPv6 address> <host>` with `-v`
- fails with `SSL: no alternative certificate subject name matches target <hostname|IPv4 address|IPv6 address> '<host>'`, exit 60

The lines ` common name: ... (matched)`, `SSL: certificate subject name '...' does not match ...` and
`SSL: unable to obtain common name from peer certificate` are gone. QUIC uses the same function.

Start at `OpenSslHostNameText.cs` and `CertificateNameConstraints.cs`, and find the managed check
that accepts the Common Name. The release also changed `lib/vtls/hostcheck.c`: "do not strip trailing
dot from dNSName/CN". Do that here too. The Schannel build has its own check, which this release's
notes do not change: leave Windows' answers alone, and confirm that from `lib/vtls/schannel_verify.c`.

## Acceptance criteria

- [ ] On Linux and macOS a certificate with the host only in its Common Name fails with exit 60 and the message above, over TCP TLS and QUIC; pinned in platform-marked unit tests.
- [ ] `-k` still accepts that certificate.
- [ ] No OpenSSL text path prints a `common name:` match line.
- [ ] Windows' results for the same certificates are unchanged, pinned in `[OSCondition]` tests.
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 0cc452f7 18d24df4 8c6b4156 121c44b0 44447f62.
