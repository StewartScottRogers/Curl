---
id: BL-7316
title: Read PKCS#12 client certificates over HTTP/3 on Windows as the LibreSSL curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12LegacyEncryption.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7316 — Read PKCS#12 client certificates over HTTP/3 on Windows as the LibreSSL curl does

## Goal

`--http3-only --cert-type P12` in the Windows build accepts and refuses the files the LibreSSL build of curl does.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7305 (ADR-1893) with the official curl 8.24.0 for Windows (LibreSSL), over TCP with TLS 1.2 and 1.3. `ClientCertificateLibrary.LibreSsl` is how the loader knows this dial. What Curl does is read from its code; it was not run for these rows.

| File | curl | Curl |
| --- | --- | --- |
| An RSASSA-PSS key under RC2, RC4, DES, Blowfish or CAST5 | exit 0 | exit 58: the hand-built reader decrypts none of them |
| A file without a MAC | exit 58, `mac absent` | accepted |

## Acceptance criteria

- [x] Both rows are measured with curl 8.24.0 on Windows and with Curl, over HTTP/3, and recorded in this task.
- [x] Unit tests pin curl's exit code for each row in the Windows build's HTTP/3 dial.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured over HTTP/3 with the official curl 8.24.0 for Windows and with the built Curl. RSASSA-PSS, RSA and EC keys under RC2, RC4, DES, Blowfish, CAST5 and IDEA: curl exit 0, Curl exit 58 before and 0 now. A file without a MAC: curl exit 58, `mac absent`; Curl accepted it before and gives the same now. ADR-1932 has the whole table.
- The built Curl gives curl's exit code and `-v` messages for all 209 files, with the right and with a wrong passphrase. The five RC2 files BL-7308 left are among them. IDEA is hand-built (`Idea`), pinned with published vectors.
- Windows' own PKCS#12 import, which the base class library calls, ends the process for an encrypted key of 16 or 32 bytes that does not decrypt. HTTP/3 no longer gives it such a file. TCP still does: see BL-7352.
- Not matched: the reason `-v` prints for a file altered by hand so that its MAC is right and its key does not decrypt. Both exit 58 (ADR-1932).
- Windows: Cryptography 1638 passed, Networking 7450, Engine 3717, Console Tls and certificate tests 230. Linux: Cryptography 1634, Engine 3707, Networking 7408 with 5 failures. Those 5 convert Unicode host names and pass once the container is given `LANG=C.UTF-8`, so they come from the container. Every member changed is inside the gates.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 7db98a9f ebf760cb c271975f.
- 2026-12-24: Doing -> Done. CI run 51674165033 passed
