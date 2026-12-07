---
id: BL-6480
title: Fix fitness finding STD-327: Linux `--negotiate -L` authenticates to a redirect target on another host or port, and with `--delegation always` forwards the user's TGT there
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateHttpAuthenticator.cs, Security/Authentication/Curl.Authentication.UnitLibrary/HandBuiltKerberosSecurityContext.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd327Tests.cs]
model: opus
requirement: none
created: 2026-12-07
completed:
---
# BL-6480 — Fix fitness finding STD-327: Linux `--negotiate -L` authenticates to a redirect target on another host or port, and with `--delegation always` forwards the user's TGT there

## Goal

STD-327 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Linux `--negotiate -L` authenticates to a redirect target on another host or port, and with `--delegation always` forwards the user's TGT there. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-327`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer 3 runs against curl 8.18 and 8.23.0; orchestrator re-ran the cross-host case with and without `--delegation always`) · **Area:** HTTP Negotiate/Kerberos with redirects, Linux build · **Flag:** leaks credentials, weakens security
- **Setup:**
  - KDC: `curlreview/krb5-kdc:1` (MIT, realm `TEST.LOCAL`) started with `-e SERVICE_PRINCS="HTTP/web.test.local HTTP/evil.test.local"`, published on `127.0.0.1:29088` (TCP and UDP 88).
  - Client `krb5.conf`: `default_realm = TEST.LOCAL`, `forwardable = true`, realm `kdc = 127.0.0.1:29088`, `[domain_realm] .test.local = TEST.LOCAL`. Get a forwardable TGT for `test@TEST.LOCAL` (password `test`) with `kinit -f`; export `KRB5_CONFIG` and `KRB5CCNAME`.
  - Mock A (port 29090) and mock B (port 29091): Python HTTP servers that log every `Authorization` header. `/redir?to=U` answers `401` + `WWW-Authenticate: Negotiate` until any `Authorization: Negotiate …` arrives, then `302 Location: U`. `/chal` answers 401 Negotiate until it gets a token, then 200 `got-auth`; without a token it says `need auth`. `/plain` always answers 200. Tokens are not validated.
- **Repro:**
  - `R="--resolve web.test.local:29090:127.0.0.1 --resolve evil.test.local:29091:127.0.0.1 --resolve web.test.local:29091:127.0.0.1"`
  - (1) `curl-port -s $R --negotiate -u : -L -w " %{http_code}" "http://web.test.local:29090/redir?to=http%3A%2F%2Fevil.test.local%3A29091%2Fchal"`
  - (2) The same with `--delegation always`.
  - (3) The same with target `http://web.test.local:29091/chal` (same host, other port).
  - (4) The same with target `http://evil.test.local:29091/plain` (never challenges).
- **Expected (WSL curl 8.18 with MIT GSS-API; curl 8.23.0 in byo-curl agrees):** (1)–(3) print `need auth 401`; mock B receives requests with no `Authorization`. (4) B receives no token. A token goes to B only with `--location-trusted`.
- **Actual:** (1)–(3) print `got-auth 200`, exit 0. Mock B receives `Authorization: Negotiate YIIDCQ…`, a fresh AP-REQ for `HTTP/evil.test.local`, on its first request without any challenge, also in (4) and with `-d x`. With `--delegation always` the token is about 1.5 KB (`YIIGJQ…`) and carries the forwarded TGT, so the redirect target can act as the user. In (3) a fresh, unused AP-REQ for `HTTP/web.test.local` goes to whatever listens on the other port and could be relayed. (The Windows build sends no NTLM after a cross-host redirect; Windows Negotiate could not be tested on a non-domain PC.)
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs`: around line 295 it passes `AuthSchemePicked = result.Report.AuthSchemePicked` to every hop whether or not credentials may be sent, and `WithoutCredentials()` (around line 827) clears bearer, Digest and headers but not the picked scheme. Negotiate with `-u :` uses the ambient ccache (`NegotiateHttpAuthenticator.cs`, `HandBuiltKerberosSecurityContext.cs`), so removing `Credentials` does not stop it. Clear the picked scheme (or disable Negotiate) when the next hop is not the same origin (scheme, host and port) and `--location-trusted` is not given.
- **Acceptance check:** repros (1)–(4) print `need auth 401` (or the `/plain` body for (4)) and mock B logs only requests without `Authorization`; with `--location-trusted`, (1) still prints `got-auth 200`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] repros (1)–(4) print `need auth 401` (or the `/plain` body for (4)) and mock B logs only requests without `Authorization`; with `--location-trusted`, (1) still prints `got-auth 200`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd327Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 5949a97c ebc0e1d1 06ae493a efc6e1b7.
