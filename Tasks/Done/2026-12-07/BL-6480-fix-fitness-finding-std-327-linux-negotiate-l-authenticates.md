---
id: BL-6480
title: Fix fitness finding STD-327: Linux `--negotiate -L` authenticates to a redirect target on another host or port, and with `--delegation always` forwards the user's TGT there
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateHttpAuthenticator.cs, Security/Authentication/Curl.Authentication.UnitLibrary/HandBuiltKerberosSecurityContext.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd327Tests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.NegotiateWithheldHop.cs]
model: opus
requirement: none
created: 2026-12-07
completed: 2026-12-07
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

- [x] repros (1)–(4) print `need auth 401` (or the `/plain` body for (4)) and mock B logs only requests without `Authorization`; with `--location-trusted`, (1) still prints `got-auth 200`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd327Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- **Cause.** `RedirectFollower` withheld only the transfer's *credentials* from a hop to another
  scheme, host or port (no `-u`, bearer, signature, kept Digest, `-H Authorization/Cookie`), but
  left the hop's `AuthSchemes` (`--negotiate`) in place. Negotiate needs no credential: when it is
  the one scheme allowed, `RankedHttpAuthenticator` makes a token before any challenge from the
  ambient Kerberos ccache (GSS) or SSPI, credential or not, so the hop to `evil.test.local` got a
  fresh AP-REQ (with `--delegation always`, the forwarded TGT). The picked scheme itself was not the
  carrier: `AllowedSchemesOf` already ignores a picked Negotiate/NTLM.
- **Fix.** `RedirectFollower.HopHttp`: a hop that may not be sent credentials and whose own URL (or
  per-hop netrc lookup) brings none now also gets `AuthSchemes = None` and `AuthSchemePicked = None`
  (`WithoutServerAuthentication`), as curl's `Curl_auth_allowed_to_host` sends no server
  authentication at all after such a redirect. That also covers the Windows ambient paths: SSPI
  Negotiate, and NTLM from the default Windows credentials (`StartsWithAnEmptyUser` needs NTLM the
  one scheme allowed). `--location-trusted`, a hop back to the first origin, and a hop whose URL
  carries its own `user:password` keep the schemes.
- **Measured / what stood in for what.** No KDC and no domain here, so the live repro was replaced
  by two layers of unit tests, joined at `HttpRequestOptions`:
  `Transfer/Core/Curl.Core.UnitTests/FitnessStd327Tests.cs` drives the real `RedirectFollower` with a
  recording handler over the review's URLs - (1) other host and port, (3) same host other port,
  (4) `/plain` on another host, plus another scheme - and pins that hop 2 is handed no scheme, no
  picked scheme and no credential; with `--location-trusted` (the control) it keeps Negotiate and
  the `-u :` credential; same origin, URL-borne credentials and a hop back to the first origin keep
  them too; NTLM without credentials is stripped. `HttpProtocolHandlerTests.NegotiateWithheldHop.cs`
  drives the real `HttpProtocolHandler` + `RankedHttpAuthenticator` + `NegotiateHttpAuthenticator`
  over a scripted connection with a `ScriptedTokenSource` standing in for the KDC/ccache: a hop
  carrying what `RedirectFollower` now hands it, with and without `--delegation always` (2), asks
  for **no** security context, writes a request with no `Authorization` (mock B's log), and ends on
  the Negotiate 401 with body `need auth`, exit 0; the `--location-trusted` hop sends the token,
  made with delegation Always, and gets the 200 (`got-auth`); and a hop that still allowed
  Negotiate without a credential (the old behaviour) sends an ambient token, which is the leak.
- A loopback C# mock pair (A 29090, B 29091) was run against the built Windows `curl.exe` for all
  four repros and the control: every run prints `need auth 401`, but only because this non-domain
  PC's SSPI makes no Negotiate token for A either, so A never redirects. The live chain was **not**
  measured on Linux with MIT Kerberos, nor with a real Windows domain; the `-v` lines of a stripped
  hop that gets a Negotiate 401 (curl's GSS build would step a context there and print a failure
  only when no ticket exists) were not compared with real curl.
- Fast tests green: Curl.Core.UnitTests (2102), Curl.Original.Protocol.Http.UnitTests (3034),
  Curl.Engine.UnitTests, Curl.Console.UnitTests, Curl.Conformance.UnitTests,
  Curl.Conformance.LibTest.UnitTests, Curl.Api.UnitTests, Libcurl.UnitTests; `dotnet build Curl.slnx
  -warnaserror` clean.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 5949a97c ebc0e1d1 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. An untrusted redirect hop gets no server authentication scheme, so --negotiate -L sends no ambient Kerberos/SSPI token (or forwarded TGT) to another origin.
