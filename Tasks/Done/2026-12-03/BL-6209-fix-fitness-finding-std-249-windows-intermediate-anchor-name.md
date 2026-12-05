---
id: BL-6209
title: Fix fitness finding STD-249: Windows intermediate anchor: name constraints are not applied to the names of intermediate CAs below the anchor
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/CertificateNameConstraints.cs, Curl.Networking.UnitTests/CertificateNameConstraintsIntermediateNamesTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6209 — Fix fitness finding STD-249: Windows intermediate anchor: name constraints are not applied to the names of intermediate CAs below the anchor

## Goal

STD-249 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows intermediate anchor: name constraints are not applied to the names of intermediate CAs below the anchor. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared test PKI for this finding, verbatim from the review (the Windows TLS findings STD-248, STD-249, STD-252 and STD-254 share it):

A self-signed root "R1 Root" (`root.pem`) signs every intermediate. Each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` plus any extra names stated, and is served by its own TLS server (on 127.0.0.1 and `::1`) answering `hello <leaf>`. CRLs and OCSP are served over HTTP on `127.0.0.1:41000`. **Before each run, delete every cached URL** (`certutil -urlcache http://127.0.0.1:41000/<path> delete`): Windows shares fetched CRL and OCSP answers across processes. The reviewer's generators are `gen.py`…`gen4.py` (Python `cryptography`), the server is `srv.py` and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** High (weakens trust checking: a sub-CA whose own names break the anchor's constraints is accepted) · **Confidence:** Confirmed (2 runs each plus root-anchor controls; re-verified by the orchestrator) · **Area:** HTTPS name constraints, Windows build. Next to the STD-235 fix.
- **Certificates:** each "top" CA is under root and carries critical nameConstraints; each "mid" CA is issued by its top with the names below; each leaf is issued by its mid with the base SAN only. The server sends leaf + mid + top. Anchor: `--cacert <top>.pem`.

| Top (constraint) | Mid | Mid's names |
| --- | --- | --- |
| `t_dx` (excluded DNS `evil.test`) | `m_dx_dnsbad` / `m_dx_edi` | SAN `DNS:evil.test` / SAN ediPartyName |
| `t_dp` (permitted DNS `localhost`, IP `127.0.0.0/8`, `::1/128`) | `m_dp_dnsbad` | SAN `DNS:evil.test` |
| `t_dirp` (permitted dirName `O=Good`; leaf subject `CN=localhost,O=Good`) | `m_dirp_subjbad` | subject `CN=mid,O=Evil` |
| `t_ipx` (excluded IP `10.0.0.0/8`) | `m_ipx_bad` | SAN IP `10.1.1.1` |
| `t_ex` (excluded email `evil.test`) | `m_ex_bad` | SAN `email:ca@evil.test` |
| `t_upn` (excluded UPN `evil.test`) | `m_upn_bad` | SAN UPN `ca@evil.test` |
| `nc2top` (excluded DNS `evil.test`) | `n_2mid_rid` / `n_2mid_x400` | SAN registeredID `1.2.3.4` / SAN x400Address |

- **Repro:**
  - `curl -sS --ssl-no-revoke --cacert t_dx.pem https://localhost:<port of m_dx_dnsbad>/`
  - `curl -sS --ssl-no-revoke --cacert t_dirp.pem https://localhost:<port of m_dirp_subjbad>/`
  - `curl -sS --ssl-no-revoke --cacert nc2top.pem https://localhost:<port of n_2mid_rid>/`
- **Expected (REF1 8.22 Schannel), exit 60:** `schannel: error 0x00008000` for m_dx_dnsbad, m_ipx_bad, m_ex_bad, m_upn_bad; `0x00004000` for m_dp_dnsbad, m_dirp_subjbad; `0x00001000` for m_dx_edi, n_2mid_rid, n_2mid_x400. Schannel does not check a mid's CN as a DNS name, a mid's subject emailAddress, or an unknown otherName (controls `m_dp_uri`, `m_ex_subj`, `m_dx_other` exit 0, and the port matches). With `--cacert root.pem` the port already matches in every case.
- **Actual (.NET Windows):** `hello <leaf>`, exit 0, for every case in the table.
- **Likely location:** `Curl.Networking.UnitLibrary/CertificateNameConstraints.cs`, `FindViolationAmong`: the Schannel branch calls `FindViolationAgainst(certificates.Skip(1), () => ReadSchannelNames(certificates[0]))`, checking only the leaf's names (the class comment says so). For each constrained CA, also check the SAN names and subject DN of every intermediate below it (no CN-as-DNS and no subject emailAddress for intermediates; `0x1000` for x400 / EDI / registeredID).
- **Acceptance check:** the three repros exit 60 with `0x00008000`, `0x00004000` and `0x00001000`; `m_dx_dnsok` (mid SAN `DNS:good.test`), `m_dirp_subjok`, `m_dp_uri`, `m_ex_subj` and `m_dx_other` still exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the three repros exit 60 with `0x00008000`, `0x00004000` and `0x00001000`; `m_dx_dnsok` (mid SAN `DNS:good.test`), `m_dirp_subjok`, `m_dp_uri`, `m_ex_subj` and `m_dx_other` still exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/CertificateNameConstraintsIntermediateNamesTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in `CertificateNameConstraints.FindSchannelViolationAmong`: the Schannel build now checks each constrained CA (leaf upwards) against the server certificate's names, then each intermediate's below it; an intermediate's subject CN is never checked as a DNS name and its subject emailAddress never as an rfc822Name. Names are read lazily, once per certificate (BL-5424 kept).
- Verified end to end with a throwaway C# loopback mock (the review's PKI rebuilt: R1 root, constrained tops, mids, leaves; leaf + mid + top sent; `-sS --ssl-no-revoke --cacert <top>.pem`), Windows `curl.exe` 8.23.0 Schannel against this Curl, byte-identical stdout/stderr and exit on all 15: m_dx_dnsbad, m_ipx_bad, m_ex_bad, m_upn_bad 60 `0x00008000`; m_dp_dnsbad, m_dirp_subjbad 60 `0x00004000`; m_dx_edi, n_2mid_rid, n_2mid_x400 60 `0x00001000`; m_dx_dnsok, m_dx_other, m_dx_cn (mid CN=evil.test), m_dp_uri, m_dirp_subjok, m_ex_subj 0 `hello <mid>`. Git for Windows `curl.exe` 8.22.0 (Schannel, ADR-1528's named Windows reference) gives the same 15 answers.
- Unit tests: `Curl.Networking.UnitTests/CertificateNameConstraintsIntermediateNamesTests.cs` (8 tests, platform-neutral). Solution build clean; fast tests green in Curl.Networking.UnitTests (5175 passed) and Curl.Console.UnitTests (3584 passed).

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 8c59f93f 9b72bac1 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Schannel build checks an anchor's name constraints against the intermediates below it; 15 STD-249 cases match curl 8.23.0 and 8.22.0 Schannel; unit tests added
