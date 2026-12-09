---
id: BL-6550
title: Fix fitness finding STD-364: Linux --delegation policy does not delegate when the Kerberos credentials are in a KEYRING ccache
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs, Security/Authentication/Curl.Authentication.UnitTests/FitnessStd364Tests.cs]
model: opus
requirement: none
created: 2026-12-09
completed:
---
# BL-6550 — Fix fitness finding STD-364: Linux --delegation policy does not delegate when the Kerberos credentials are in a KEYRING ccache

## Goal

STD-364 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Linux --delegation policy does not delegate when the Kerberos credentials are in a KEYRING ccache. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-364`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent wrong operation: delegation quietly skipped, exit 0) · **Confidence:** Confirmed (2 fresh keyrings × 2 runs) · **Area:** HTTP Negotiate, Linux build
- **Setup:**
  - KDC: `curlreview/krb5-kdc:1` with `-e SERVICE_PRINCS="HTTP/evil.test.local"`, published on `127.0.0.1:42088` (TCP and UDP). Inside it: `kadmin.local -q "modprinc +ok_as_delegate HTTP/evil.test.local"`.
  - Client `krb5.conf`: `default_realm = TEST.LOCAL`, `forwardable = true`, realm `kdc = 127.0.0.1:42088`, `[domain_realm] .test.local = TEST.LOCAL`.
  - Get a forwardable TGT for `test@TEST.LOCAL` (password `test`) with `kinit -f` into a FILE ccache, copy it into `KEYRING:session:r2k` (`krb5_cc_initialize` + `krb5_cc_copy_creds`), then `export KRB5CCNAME=KEYRING:session:r2k`.
  - Mock on 42091: `/chal` answers `401` + `WWW-Authenticate: Negotiate` until any `Authorization: Negotiate` arrives, then `200 got-auth`; it logs the length of the `Authorization` header.
- **Repro:** `curl -s --resolve evil.test.local:42091:127.0.0.1 --negotiate -u : --delegation policy -o /dev/null -w "%{http_code}\n" http://evil.test.local:42091/chal`, then read the token length in the mock's log.
- **Expected (WSL curl 8.18 with MIT krb5 1.22):** a delegated token, `Negotiate YIIGJQ…` (about 2,114 characters, carrying a KRB-CRED). curl delegates with KEYRING, DIR and FILE ccaches alike.
- **Actual (.NET Linux):** `200`, exit 0, with an undelegated token `YIIDCQ…` (1,054 characters), the same as `--delegation none`. With a DIR or FILE ccache the port does delegate (2,046 or 2,022 characters). `--delegation always` delegates with every ccache type.
- **Likely location:** `Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs`, lines 40–47. Under `Policy` the hand-built route goes first; it reads only FILE and DIR caches and answers `NoCredentials` for KEYRING (and probably KCM), and the fallback system GSS-API context is built without delegation. ADR-1554 says this matches curl "when its GSS-API cannot delegate by policy", but MIT GSS-API can. Fix: teach the hand-built ccache reader KEYRING and KCM, or in the fallback read the ticket's ok-as-delegate flag and ask the system context for delegation when it is set.
- **Acceptance check:** with `KRB5CCNAME=KEYRING:session:<name>` and `+ok_as_delegate`, the repro's token is the size of the `--delegation always` token (about 2 KB); without the flag it stays about 1 KB.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] with `KRB5CCNAME=KEYRING:session:<name>` and `+ok_as_delegate`, the repro's token is the size of the `--delegation always` token (about 2 KB); without the flag it stays about 1 KB.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Authentication/Curl.Authentication.UnitTests/FitnessStd364Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
