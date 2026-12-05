---
id: BL-6431
title: Windows LDAPS with --cacert or CertificateAuthorityBlob: match curl 8.23.0 WinLDAP's exit code (38 Server Down vs 60), Surly report
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: []
requirement: none
created: 2026-12-05
completed:
---
# BL-6431 — Windows LDAPS with --cacert or CertificateAuthorityBlob: match curl 8.23.0 WinLDAP's exit code (38 Server Down vs 60), Surly report

## Goal

On Windows, an LDAPS search against a server whose certificate is not in the Windows store gives the same exit code and message with `--cacert server.pem` (and with Curl.Api's `CertificateAuthorityBlob`) as Windows curl 8.23.0 (WinLDAP, `C:\Windows\System32\curl.exe`) gives for the same command.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-05T1400-Curl-bug-report.md`, item 3 (a question). Windows curl's WinLDAP backend checks the server against the Windows certificate store and is believed to ignore `--cacert`. On v0.4.0-preview.8 (`e3ec942795`) `curl -s -S --cacert server.pem -u alice:s3cret "ldaps://127.0.0.1:<port>/dc=example,dc=com?mail?sub?(cn=bob)"` failed with exit 60, the same as without `--cacert`. On preview.10 (`5742d1e64c`) it fails with exit 38 `LDAP local: bind via ldap_win_bind Server Down`; without `--cacert` it is still 60. Server: `surl --directory site --cert server.pem --key server.key --user alice:s3cret ldaps://127.0.0.1:<port>/ ldap://127.0.0.1:<port2>/` (the Surly book's `ldaps-search-over-tls` recipe, `Z:\repos\Surly\Book`). Suspects: the Windows client-certificate commits BL-6422/6423/6428 in `Transfer/Networking/Curl.Networking.UnitLibrary` (`SslStreamTlsProvider.cs`, `AutomaticClientCertificate.cs`, `TlsFailureMessages.cs`). Measure the real curl first; if it gives 38, record that and change nothing but a test; if it gives 60, fix Curl.

## Acceptance criteria

- [ ] Windows curl 8.23.0's exit code and stderr for the command above, with and without `--cacert`, are recorded in Notes.
- [ ] Curl gives the same exit code and stderr as that measurement in both cases, pinned by a `[OSCondition(OperatingSystems.Windows)]` unit test (or, if the measurement is 38, a test pinning 38).
- [ ] The cause (the commit between `e3ec942795` and `5742d1e64c` that changed it) is named in Notes.
- [ ] `dotnet build` is clean and the fast tests of the changed projects are green.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 2243ba17 c59e22ff 072bddb9 1f55dff0.
