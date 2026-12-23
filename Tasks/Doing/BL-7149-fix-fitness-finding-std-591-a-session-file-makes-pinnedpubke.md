---
id: BL-7149
title: Fix fitness finding STD-591: A session file makes `--pinnedpubkey`, `--crlfile` and `SECLEVEL` checks pass
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionCache.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7149 — Fix fitness finding STD-591: A session file makes `--pinnedpubkey`, `--crlfile` and `SECLEVEL` checks pass

## Goal

Finding STD-591 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-591 [High] (new): A session file makes `--pinnedpubkey`, `--crlfile` and `SECLEVEL` checks pass

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **High, Confirmed (3+ runs). TLS session resumption. Linux.**
- **Set-up:** nginx 1.30.8, TLS 1.3, `ssl_session_cache shared:s:1m; ssl_session_tickets on;`, certificate `leaf.pem`.
- **Repro:**
```
rm -f f
curl -q -sS -m 8 --cacert root.pem --ssl-sessions f https://localhost:P/
curl -q -sS -m 8 --cacert root.pem --ssl-sessions f --pinnedpubkey sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA= -w '%{http_code}' https://localhost:P/
```
- **Expected:** exit 90, `SSL: public key does not match pinned public key`. The port does this without the file. The references have no `--ssl-sessions`, but when they resume in one process they still refuse (90/60/60).
- **Actual:** 200, exit 0. The second command also passes with:
  - `--crlfile` listing the leaf as revoked (control: exit 60)
  - `--ciphers DEFAULT@SECLEVEL=3` (control: exit 60)
  - `-k` on both commands plus the wrong pin
- **Not bypassed:** `-k` then verify, another `--cacert`, a wrong name, `--cert-status`, a changed client certificate.
- **Source:** `TlsSessionCache.PeerKey` (`Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionCache.cs`). Its key omits the pin, CRL file, `--capath` and ciphers.
- **Acceptance:** the second command exits 90; the CRL and SECLEVEL variants exit 60; an unchanged second command still resumes.
- **Second check by the orchestrator:** the wrong-pin case was reproduced twice on Linux against `openssl s_server`. The CRL and SECLEVEL cases rest on the reviewer.

## Acceptance criteria

- [ ] STD-591's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: b4412c95 be179a8f 06ae493a c271975f efc6e1b7.
