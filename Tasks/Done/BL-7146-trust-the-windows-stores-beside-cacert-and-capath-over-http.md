---
id: BL-7146
title: Trust the Windows stores beside --cacert and --capath over HTTP/3 when --ca-native is given
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7146 — Trust the Windows stores beside --cacert and --capath over HTTP/3 when --ca-native is given

## Goal

`--ca-native` over HTTP/3 on Windows adds the Windows stores to `--cacert` and `--capath`, as curl 8.24.0 does.

## Context

Found in BL-7138, measured on 2026-12-23 on Windows with curl 8.24.0 and `--http3-only`: with `--ca-native` curl names and trusts both the
Windows stores and the file or directory given. Curl uses only one of them.

## Acceptance criteria

- [x] `--ca-native` with `--cacert`, and with `--capath`, accepts a server under either source, pinned by unit tests.
- [x] A certificate under neither source is still refused.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit `80b2bd369f`. Decision and measurements: ADR-1867 (amends ADR-1796). Cause: `QuicDialer` judged by one source, the Windows stores or the roots given.
- `ServerCertificateVerification.TrustsOwnRootsBesideTheWindowsStores`, set by `QuicDialer`, puts the `--cacert` and `--capath` roots beside the system store. An
  unusable `--cacert` file is passed over with the directory, and `-v` says so.
- Tests: a full connect accepts a server under either root given and refuses one under neither. Acceptance by the Windows stores is pinned on the judgement alone
  (`Judge_AChainTheWindowsStoresTrust_IsAcceptedBesideTheRootsGiven`), because a connect would need a root installed in the computer's stores.
- Compared on Windows with curl 8.24.0 (`dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj -- --http3-only ...`) against three nginx servers
  on this computer: 21 option sets, each on all three servers, give the same exit codes, and the trust lines of `-v` are the same in the three sets compared.
  Not compared with the built curl: a server the Windows stores trust, which needs a public server or an installed root.
- Results: Networking 6,694 passed (38 skipped), Networking.IntegrationTests 19 (2 skipped), Output 991, Abstractions 2,162, Engine 3,695, Console 3,964,
  Conformance 4,712; format clean; every member changed inside the gates. The Networking gate run from Networking's tests alone lists 8 members, none changed here.
- Not verified: whether curl checks revocation for a certificate only the Windows stores trust; the stricter check stays. The whole solution was not built.
- Linux CI (runs 51517751667 and 51522980385) failed one row of `ConnectMultiplexedAsync_WithCaNativeOnTheWindowsBuild_...`, `--cacert <other> --capath`; in a Linux container it
  failed 8 times of 8. The test was wrong, not the product: its two roots had one subject name and no key identifiers. curl 8.24.0 refuses exactly that case (60)
  on Windows with `--ca-native` and on Linux (exit 35 over TCP), even with key identifiers, because it does not look in the directory for a name the file holds.
  The row now uses roots of two names, the case ADR-1867 measured.
- Roots sharing a name were then compared on Linux with the built Curl, over TCP and HTTP/3, both orders, in one file and in one directory: with key identifiers curl and
  Curl accept a server signed by either; without them both try the first alone. Pinned by `SameNamedRootsTests`. One difference, not a security one: with the other root in
  `--cacert` and the signer in `--capath`, both with key identifiers, curl gives 60 and Curl 0 (BL-7293).
- Follow-ups: BL-7276 (`CURL_CA_BUNDLE`), BL-7270 (`--crlfile` with the Windows stores alone).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d788ce85 2a396252 c271975f.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
