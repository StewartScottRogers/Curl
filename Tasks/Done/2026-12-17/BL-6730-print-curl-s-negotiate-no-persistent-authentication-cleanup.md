---
id: BL-6730
title: Print curl's Negotiate 'no persistent authentication: cleanup existing context' line on a reused connection (STD-452 c)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IConnection.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/HttpNegotiateConnectionState.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/HttpNegotiateStage.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/HttpNegotiateConnectionStateTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/IConnectionTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PooledConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PoolEntry.cs, Transfer/Networking/Curl.Networking.UnitTests/PooledConnectionNegotiateStateTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiatePersistence.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ExchangeSetup.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.NegotiatePersistence.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6730 — Print curl's Negotiate 'no persistent authentication: cleanup existing context' line on a reused connection (STD-452 c)

## Goal

On a connection whose previous request carried a Negotiate `Authorization` and drew a non-401 response, the next
request that sends Negotiate on that same connection prints curl's `* Curl_output_negotiate, no persistent
authentication: cleanup existing context` line before its `Server auth using Negotiate` line, as curl 8.23.0 does.

## Context

Split off BL-6710 (which fixed STD-452 (a) and (b), the GSS error lines, and the NTLMSSP check) because it needs
per-connection Negotiate state the HTTP handler does not keep today. From the outside fitness review of
2026-12-10T2143 (commit `ff1554e1d3`, target curl 8.23.0, ADR-1528). The finding, verbatim:

### STD-452: Linux HTTP Negotiate: GSS error lines differ from curl 8.23.0, and the port never calls gss_acquire_cred / never removes NTLMSSP from SPNEGO's mechanisms

- **Severity:** Low · **Confidence:** Confirmed for the messages; Probable (from curl's source) for the mechanism difference · **Area:** HTTP Negotiate (Kerberos) · **Platform:** Linux
- **Servers:** `curlreview/krb5-kdc:1` (realm TEST.LOCAL, KDC published on 22088) and `curlreview/apache-gssapi:1` (`/negotiate/`, published on 22080), on one Docker network as in the review workspace's `docker/apache-gssapi/README.md`. Client `krb5.conf` with `kdc = 127.0.0.1:22088`; ticket from `kinit test` (password `test`).
- **Repro:**
  - (a) `KRB5CCNAME=FILE:/tmp/none curl -sS -v --resolve web.test.local:22080:127.0.0.1 --negotiate -u : http://web.test.local:22080/negotiate/ -o /dev/null`
  - (b) valid ticket, `--service-name bogus`, same URL.
  - (c) valid ticket, `-L` on `http://web.test.local:22080/negotiate` (301 to `/negotiate/` on the reused connection).
- **Expected (curl 8.23.0):** (a) `* gss_acquire_cred() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. No Kerberos credentials available (default cache: FILE:/tmp/none).` twice, then 401. (b) `* gss_init_sec_context() failed: Server bogus/web.test.local@TEST.LOCAL not found in Kerberos database.`, then 401. (c) `* Curl_output_negotiate, no persistent authentication: cleanup existing context` before the second request (8.18 prints it too).
- **Actual:** (a) `* gss_init_sec_context() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. SPNEGO cannot find mechanisms to negotiate.` (the 8.18 wording). (b) `* gss_init_sec_context() failed: Unspecified GSS failure.  Minor code may provide more information.` (c) the cleanup line is missing. HTTP and exit codes match 8.23.0.
- **Behaviour note:** curl 8.23.0 (`lib/vauth/spnego_gssapi.c`, `HAVE_GSS_SET_NEG_MECHS`) acquires default credentials and calls `gss_set_neg_mechs` to exclude NTLMSSP (OID 1.3.6.1.4.1.311.2.2.10). With gss-ntlmssp installed, the port's SPNEGO could negotiate NTLM where curl would not (not tested).
- **Likely location:** `Security/Kerberos/Curl.Kerberos.UnitLibrary/` (SPNEGO context) and `Transfer/Engine/Curl.Engine.UnitLibrary/NegotiateFailureRecordingTransferEvents.cs`; for (c) see curl `lib/http_negotiate.c`.
- **Acceptance check:** (a), (b) and (c) produce 8.23.0's lines exactly; a unit test asserts that the SPNEGO mechanism set excludes the NTLMSSP OID.

What curl does (curl-8_23_0 `lib/http_negotiate.c` `Curl_output_negotiate` and `lib/http.c`): the connection keeps
a Negotiate state. A request that sends Negotiate sets it `DONE`; a response other than 401 then sets it `SUCC`
(`http.c` near line 4073). A 401 carrying a Negotiate token sets `RECV`, and the next output then marks
`havemultiplerequests`. On the next output with state `SUCC`, `noauthpersist` becomes `!havemultiplerequests` unless
a `Persistent-Auth:` header set it (`http.c` line ~3530, which also prints `Negotiate: noauthpersist -> %d, header
part: %s`). With `noauthpersist` and `SUCC`, curl prints the cleanup line, resets the context and makes a fresh
token; without it (persistent authentication) curl sends no `Authorization` at all on later requests. A new
connection starts at `NONE`, so no line.

Measured with curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`, MIT krb5 1.22.3) against those two containers on a
private Docker network (`web.test.local` resolving to the Apache container, `kdc` to the KDC, krb5.conf `kdc = kdc`),
repro (c): `* Issue another request to this URL: 'http://web.test.local/negotiate/'`, `* Reusing existing http:
connection with host web.test.local`, `* Curl_output_negotiate, no persistent authentication: cleanup existing
context`, `* Server auth using Negotiate with user ''`, then the second GET with a fresh token. The port prints the
same lines without the cleanup line. Measure Curl on Linux with a `linux-x64` publish
(`dotnet publish Hosts/Curl/Curl.Console -c Release -r linux-x64 --self-contained -p:PublishAot=false`) run in the
`curlreview/apache-gssapi:1` image (it has `kinit`), with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`.

Where to start: the hop's first authorization in `HttpProtocolHandler.FirstAuthorization.cs`, and whatever tells
the HTTP handler that a pooled connection is reused (`PooledConnection.cs`); the connection needs to carry the
Negotiate state across requests. Windows (SSPI build) uses the same `http_negotiate.c`, so check whether curl's
Schannel build prints the line too (`Record-CurlExchange.ps1` against an IIS or a loopback Negotiate stand-in) and
pin each platform's answer.

## Acceptance criteria

- [x] Repro (c) on Linux prints `* Curl_output_negotiate, no persistent authentication: cleanup existing context` right after `* Reusing existing http: connection with host web.test.local`, as curl 8.23.0 does, and no such line on a new connection or on the first request.
- [x] A `Persistent-Auth: true` response header makes later requests on the connection send no Negotiate `Authorization`, and `Persistent-Auth:` prints curl's `Negotiate: noauthpersist -> N, header part: ...` line, or a note under Notes says why not, with what was measured.
- [x] A focused unit test in the HTTP library's own `.UnitTests` project pins the line (ADR-0482); it does not need `TestCategory=Integration`, and it is platform-neutral or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Design (ADR-1628): `IConnection.NegotiateState` (default null) holds curl's per-connection Negotiate stage and flags
  (`HttpNegotiateConnectionState`, `HttpNegotiateStage` in Protocol.Abstractions); `PooledConnection` gives its
  `PoolEntry`'s instance, so every lease of a connection shares it and a new connection starts at None. The HTTP
  handler (`HttpProtocolHandler.NegotiatePersistence.cs`) moves it for the origin as `Curl_output_negotiate`,
  `Curl_input_negotiate`, `http_check_auth_closure` and the `Persistent-Auth:` header do in curl 8.23.0's source.
  Platform-neutral; Windows output is unchanged where measurable (System32 curl 8.23.0 makes no token for a loopback
  stand-in, `SEC_E_NO_CREDENTIALS`, and prints no cleanup line across a reused 301; Curl the same).
- Measured on Linux in Docker (network with `curlreview/krb5-kdc:1`, `curlreview/apache-gssapi:1`, `kinit test`):
  curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`) and a linux-x64 publish of this branch (run in the apache-gssapi
  image) print the same filtered `-v` (`*` lines, GET, Authorization, status and auth headers) for repro (c) `-L
  http://web.test.local/negotiate` and for two URLs on one connection: the cleanup line right after `Reusing existing
  http: connection with host web.test.local`, none on the first request.
- `Persistent-Auth`: implemented from curl's source (`lib/http.c` 3528-3541: `noauthpersist` = value starts with
  `false`, line `Negotiate: noauthpersist -> N, header part: <value>` before the header) and pinned by unit tests
  (true: next request sends no `Authorization`; False: next request cleans up). Not measured against a live server:
  Apache `mod_auth_gssapi` never sends the header, and no IIS is reachable here.
- Also from the source, pinned: after a challenge token was answered (multi-leg) the next request sends no
  `Authorization`; a bare `Negotiate` 401 after a success writes `Negotiate auth restarted`.
- Gates (cobertura from each library's own fast tests; Measure-CodeQuality not run on Http by lane rule): every added
  or changed member 100% line and branch. Complexity: PlanForNegotiateState 4, PlanForNegotiateRequest 4,
  IsAuthenticated 4, CleansUpContext 2, NoteRequestsBefore 6, NoteTokenSent 4, CarriesNegotiateToken 2,
  ReadNegotiateHeader 8, ReadPersistentAuth 2, ReadNegotiateChallenge 8, NoteNegotiateResponse 6,
  ReportAuthorizationLines 8, ExchangeAsync MoveNext 8; Abstractions `Reset` 1, `IConnection.get_NegotiateState` 1;
  Networking `PooledConnection.get_NegotiateState` 1.
- Tests (fast): Http 3213 passed, Networking 5832, Protocol.Abstractions 1946, Curl.Console 3763, Conformance
  Negotiate/GSS subset 20; all green. Builds of every changed project clean with `-warnaserror`.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 3bccd183 e061ebb4 7df04988 c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. Reused connections print curl's Negotiate cleanup line; Persistent-Auth and multi-leg persistence follow curl's source; measured on Linux against MIT KDC + Apache GSSAPI.
