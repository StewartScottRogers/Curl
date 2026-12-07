---
id: BL-6431
title: Windows LDAPS with --cacert or CertificateAuthorityBlob: match curl 8.23.0 WinLDAP's exit code (38 Server Down vs 60), Surly report
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapsCacertBeforeWinLdapHandshakeTests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6431 — Windows LDAPS with --cacert or CertificateAuthorityBlob: match curl 8.23.0 WinLDAP's exit code (38 Server Down vs 60), Surly report

## Goal

On Windows, an LDAPS search against a server whose certificate is not in the Windows store gives the same exit code and message with `--cacert server.pem` (and with Curl.Api's `CertificateAuthorityBlob`) as Windows curl 8.23.0 (WinLDAP, `C:\Windows\System32\curl.exe`) gives for the same command.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-05T1400-Curl-bug-report.md`, item 3 (a question). Windows curl's WinLDAP backend checks the server against the Windows certificate store and is believed to ignore `--cacert`. On v0.4.0-preview.8 (`e3ec942795`) `curl -s -S --cacert server.pem -u alice:s3cret "ldaps://127.0.0.1:<port>/dc=example,dc=com?mail?sub?(cn=bob)"` failed with exit 60, the same as without `--cacert`. On preview.10 (`5742d1e64c`) it fails with exit 38 `LDAP local: bind via ldap_win_bind Server Down`; without `--cacert` it is still 60. Server: `surl --directory site --cert server.pem --key server.key --user alice:s3cret ldaps://127.0.0.1:<port>/ ldap://127.0.0.1:<port2>/` (the Surly book's `ldaps-search-over-tls` recipe, `Z:\repos\Surly\Book`). Suspects: the Windows client-certificate commits BL-6422/6423/6428 in `Transfer/Networking/Curl.Networking.UnitLibrary` (`SslStreamTlsProvider.cs`, `AutomaticClientCertificate.cs`, `TlsFailureMessages.cs`). Measure the real curl first; if it gives 38, record that and change nothing but a test; if it gives 60, fix Curl.

## Acceptance criteria

- [x] Windows curl 8.23.0's exit code and stderr for the command above, with and without `--cacert`, are recorded in Notes.
- [x] Curl gives the same exit code and stderr as that measurement in both cases, pinned by a `[OSCondition(OperatingSystems.Windows)]` unit test (or, if the measurement is 38, a test pinning 38).
- [x] The cause (the commit between `e3ec942795` and `5742d1e64c` that changed it) is named in Notes.
- [x] `dotnet build` is clean and the fast tests of the changed projects are green.

## Notes

Outcome: 38 is what curl 8.23.0 with WinLDAP does. No product code changed.

Measured 2026-12-05 against `C:\Windows\System32\curl.exe` (`curl 8.23.0 (Windows) libcurl/8.23.0 Schannel zlib/1.3.2 WinIDN WinLDAP`). The server was the book's recipe: Surl v0.1.16 (`Z:\repos\Surly\.rel\p25\bin\surl\surl.exe --directory site --cert server.pem --key server.key --user alice:s3cret ldaps://127.0.0.1:48636/ ldap://127.0.0.1:48389/`), with a self-signed `CN=127.0.0.1` certificate made by the recipe's `openssl req` line. The command was `curl -s -S [--cacert server.pem] -u alice:s3cret "ldaps://127.0.0.1:48636/dc=example,dc=com?mail?sub?(cn=bob)"`:

- Without `--cacert`: exit 60, stdout empty, stderr
  `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`
  followed by curl's usual `More details here: https://curl.se/docs/sslcerts.html` paragraph.
- With `--cacert server.pem`: exit 38, stdout empty, stderr `curl: (38) LDAP local: bind via ldap_win_bind Server Down`.
- With `-k`: exit 0 and bob's entry.

So WinLDAP does not ignore `--cacert`. curl checks the certificate against the CA file on its own connection first. When the CA vouches for it, WinLDAP's own handshake, which trusts only the Windows store, ends the bind as `Server Down`.

Curl v0.4.0-preview.10 (the `Surly.Curl.win-x64` 0.4.0-preview.10 package `curl.exe`, built from `5742d1e64c`) gives byte-identical stdout, stderr and exit code to real curl in both cases (checked with `cmp`). Preview.8 (`e3ec942795`) gave exit 60 with `--cacert`, so preview.8 was the one that differed from curl. There are no product-code changes between `5742d1e64c` and the current tip, only `Tasks/`. Curl.Api's `CertificateAuthorityBlob` takes the same path: `TlsClientOptionsMapping.NamesCertificateAuthority` counts a CA blob (`TlsClientOptionsMappingCertificateAuthorityTests.NamesCertificateAuthority_CaBlob_IsTrue`). The Surly book's `cacert-windows` and `ca-blob-ignored` cases should therefore expect 38.

Cause: `8689282c09` `fix(ldap): check --cacert on curl's own ldaps connection before WinLDAP's handshake (BL-6393)`. It is in `5742d1e64c` and not in `e3ec942795`. It was a deliberate fix to match curl 8.23.0 (STD-281), not a regression, and it is unrelated to the client-certificate commits BL-6422/6423/6428.

Pinned by `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapsCacertBeforeWinLdapHandshakeTests.cs`, which needs no `[OSCondition]`. It drives the WinLDAP dialect with a fake connector, so it is platform-neutral:
- `ExecuteAsync_WinLdapLdapsWithCredentialsAndACaTheServerMatches_OpensWinLdapsOwnConnectionAndFailsWithServerDown` asserts `LdapCannotBind` (38) and `LDAP local: bind via ldap_win_bind Server Down`.
- `..._ACaTheServerDoesNotMatch_FailsWithCurlsOwnExit60` asserts 60.

No new test was added, because these two already pin the measured answer.

Verification: `dotnet build -m:4 Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests` gave 0 errors. The fast tests of `Curl.Original.Protocol.Ldap.UnitTests` passed 993/993, including both pinning tests. No project changed, so `Measure-CodeQuality.ps1` had nothing to measure.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 2243ba17 c59e22ff 072bddb9 1f55dff0.
- 2026-12-05: Doing -> Done. curl 8.23.0 WinLDAP also exits 38 Server Down with --cacert (60 without); Curl matches byte-for-byte since BL-6393, already pinned by LdapsCacertBeforeWinLdapHandshakeTests
