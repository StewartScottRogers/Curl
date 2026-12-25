---
id: BL-7075
title: Apply @SECLEVEL above 2 to what the OpenSSL build offers, and accept it after an IANA suite name
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OfferedSecurityLevel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherString.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslGroupList.cs, Transfer/Networking/Curl.Networking.UnitLibrary/CurvesAndSignatureAlgorithms.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientSettings.cs, Security/Tls/Curl.Tls.UnitLibrary/TlsHandshakeFailure.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7075 — Apply @SECLEVEL above 2 to what the OpenSSL build offers, and accept it after an IANA suite name

## Goal

`--ciphers` with `@SECLEVEL` behaves as in curl 8.24.0 at every level.

## Context

Left over from BL-6975 (ADR-1684). Levels above 2 should also restrict the suites, groups and signature algorithms offered: at level 4, P-256 and Ed25519 leaves give exit 60 where curl gives 35. An IANA suite name followed by `@SECLEVEL=` exits 59; curl accepts it.

## Acceptance criteria

- [x] Both cases give curl 8.24.0's exit code, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit `3b5c7621c8`, ADR-1783 (amends ADR-1684 and ADR-0154).

Cause: `@SECLEVEL=` reached the certificates only. The OpenSSL build offered every suite, group and signature scheme at any
level, and an IANA suite name was read whole, so nothing could follow it.

Now the OpenSSL build offers only what reaches the level, and an IANA name is a word like any other. Compared with curl 8.24.0
on OpenSSL 4.1.1 (Linux, `openssl s_server`):

- 240 command lines, over eleven server certificates, suite lists, IANA names and DHE groups: same exit codes. 17 differ only in `ssl/tls alert` for
  `tls alert`, which is the OpenSSL version's.
- 134 `--curves` and `--sigalgs` command lines: 132 the same.

The other two are `--sigalgs RSA+SHA1` at `@SECLEVEL=0`: Curl's hello has no SHA-1 schemes. Filed as BL-7142.

Found on the way and fixed: the hand-built client accepted a DHE prime of 1024 bits at the default level. curl refuses one under
2048 there, with `dh key too small`; the limit now follows the level.

Not measured: macOS. Windows (Schannel) and HTTP/3 are unchanged.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 57b1fbe5 c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51310824410 passed on Windows, Linux and quality; macOS tests are skipped
