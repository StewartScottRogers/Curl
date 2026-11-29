---
id: BL-6107
title: Fix fitness finding STD-235: Windows: registeredID name constraints are ignored below an intermediate anchor
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/CertificateNameConstraints.cs, Curl.Networking.UnitTests/ServerCertificateVerificationTests.NameConstraints.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6107 — Fix fitness finding STD-235: Windows: registeredID name constraints are ignored below an intermediate anchor

## Goal

STD-235 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: Windows: registeredID name constraints are ignored below an intermediate anchor. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared setup: A self-signed `root.pem` signs every intermediate: `intOC3.pem` (OCSP tests) and name-constraint CAs `ncExclRid.pem` (critical nameConstraints, excluded registeredID `1.2.3.4`) and `ncPermRid.pem` (permitted registeredID `1.2.3.4`). An HTTP server on `127.0.0.1:21383` serves CRLs and answers OCSP; each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` unless stated and is served by its own TLS server answering `hello <leaf>`. **With `--cacert root.pem` (the Windows chain engine) the port matches curl in every case.** Before each run, delete every cached `127.0.0.1:2138x` URL (`certutil -urlcache <url> delete`): Windows shares fetched CRL and OCSP responses across processes. The reviewer's generator is `gen6.py`, the server `servers3.py` (`PREFIX=z_ HTTPPORT=21383`) and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (2 runs each, plus the root-anchor control; re-verified by the orchestrator) · **Area:** HTTPS name constraints, Windows build, intermediate anchor. Next to the STD-218 fix.
- **Certificates:** leaves with SAN `DNS:localhost, IP:127.0.0.1, IP:::1` plus one registeredID: under `ncExclRid.pem` — `z_rid_bad` (RID `1.2.3.4`), `z_rid_ok` (`1.2.3.5`), `z_rid_child` (`1.2.3.4.1`); under `ncPermRid.pem` — `z_ridp_bad` (`1.2.3.5`), `z_ridp_ok` (`1.2.3.4`), `z_ridp_none` (no RID).
- **Repro:**
  - `curl -sS --cacert ncExclRid.pem --ssl-no-revoke https://localhost:<port of z_rid_bad>/`
  - `curl -sS --cacert ncPermRid.pem --ssl-no-revoke https://localhost:<port of z_ridp_bad>/`
- **Expected (REF):** exit 60 `curl: (60) schannel: error 0x00001000` (CERT_TRUST_HAS_NOT_SUPPORTED_NAME_CONSTRAINT) for every RID-bearing leaf; `z_ridp_none` exits 0.
- **Actual (.NET):** `hello z_rid_bad` / `hello z_ridp_bad`, exit 0 (and the same for `z_rid_ok`, `z_rid_child`, `z_ridp_ok`). A leaf carrying an excluded registeredID is accepted.
- **Likely location:** `Curl.Networking.UnitLibrary/CertificateNameConstraints.cs`: `ConstrainedNameTags` / `SchannelAlternativeNameTags` (~lines 56–76) have no registeredID `[8]` tag, so both the subtree and the SAN entry are skipped. Return `UnsupportedNameSyntax` (0x1000) as CryptoAPI does.
- **Acceptance check:** both repro commands exit 60 with `schannel: error 0x00001000`; `z_ridp_none` exits 0.

## Acceptance criteria

- [x] both repro commands exit 60 with `schannel: error 0x00001000`; `z_ridp_none` exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced by code reading and measurement: `ConstrainedNameTags` and `SchannelAlternativeNameTags` lacked registeredID `[8]`. Fixed in `CertificateNameConstraints.cs` (ADR-1480).
- Measured CryptoAPI (`X509Chain`) and `openssl verify` 3.5.9: Schannel build flags any registeredID leaf name under any name constraints (0x1000, OR-ed with not-permitted/excluded); OpenSSL build answers 51 only when a registeredID subtree applies.
- End to end over loopback TLS: this Curl and curl 8.21.0 Schannel gave the same answers for z_rid_bad, z_rid_ok, z_ridp_bad (exit 60, 0x00001000), z_ridp_none (exit 0) and an excluded-DNS-plus-registeredID leaf (0x00009000).
- The existing test `VerifyPeer_AlternativeNameOfAnUnconstrainedKind_Accepts` pinned the wrong Schannel behaviour (a registeredID under DNS constraints) and was replaced.
- Added to `touches`: `Curl.Networking.UnitTests/ServerCertificateVerificationTests.NameConstraints.cs` (the focused unit tests, ADR-0482); no other task in Doing names it.
- Build clean. Fast tests: all pass but one unrelated load-dependent failure in `Curl.Conformance.Extended.UnitTests`, which passes alone (filed BL-6122). The new `VerifyPeer` test is Windows only; the others build no chain, so are platform neutral.
- `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary`: 0 failing members.
- Follow-up filed: BL-6121 (x400Address and ediPartyName, the same gap).

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 742ad857 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. A registeredID name below a name-constrained intermediate anchor is refused with exit 60, as curl refuses it.
