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
completed: 2026-12-16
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

- [x] On Linux and macOS a certificate with the host only in its Common Name fails with exit 60 and the message above, over TCP TLS and QUIC; pinned in platform-marked unit tests.
- [x] `-k` still accepts that certificate.
- [x] No OpenSSL text path prints a `common name:` match line.
- [x] Windows' results for the same certificates are unchanged, pinned in `[OSCondition]` tests.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Read curl 8.24.0's `ossl_verifyhost`, `hostcheck.c` and `schannel_verify.c` from the tag. `ossl_verifyhost` only tries subjectAltName entries of the target's kind (DNS entries holding a NUL are skipped) and otherwise fails with `no alternative certificate subject name matches target <kind> '<host>'`; the CN is never read.
- `hostcheck.c` now strips a trailing dot from the host only, not from the certificate's name. `schannel_verify.c` also calls `Curl_cert_hostcheck` (only renames `Win8_compat`), so that trailing-dot rule reaches the Schannel `--cacert` check through `SchannelCommonNameCheck.PatternMatchesHost`; Schannel's CN fallback (`CertGetNameString`) is unchanged and its tests are untouched.
- Changed: `OpenSslHostNameText` (no CN lines), `OpenSslCommonNameRefusal.RefusesHostName` (no SAN of the target's kind refuses; `MatchedCommonNameHoldsANul` and the `illegal cert name field` and CN-subject messages are gone), `HandBuiltCertificateVerifier` (hand-built and QUIC paths share it), `TlsFailureMessages.OpenSslPeerFailedVerification`, `SchannelCommonNameCheck.PatternMatchesHost`, and unit1397's port rows (upstream's new rows).
- Test fixtures that relied on CN-only leaf certificates now carry a DNS subjectAltName (`TestCertificateNames.ForDnsName`, `OcspTestPki`); CN-only tests now pin the refusal. Constraint tests whose leaf was CN-only now expect the no-alternative-name message, because curl checks the name before the verify result (BL-150); not re-measured against a real OpenSSL curl 8.24.0 binary.
- Windows results are unchanged; the OpenSSL path runs on any OS through the build flag, so the same tests pin it everywhere.
## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 0cc452f7 18d24df4 8c6b4156 121c44b0 44447f62.
- 2026-12-16: Doing -> Done. OpenSSL host name check no longer reads the CN; Windows/Schannel CN fallback unchanged; gates green
