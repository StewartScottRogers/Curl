# ADR-1535: GSS-API contexts ask mutual authentication where curl passes `mutual_auth`

- Status: Accepted
- Date: 2026-12-02
- Decided by Claude under Stewart's delegation (BL-6219).

## Context

Fitness finding STD-259: on Linux, `--negotiate -u :` against Apache `mod_auth_gssapi` sent an
AP-REQ with `ap-options` 0, where curl (OpenSSL, MIT krb5) sends `0x20000000`
(`mutual-required`). The server then skipped its AP-REP, so `%{size_header}` was 290 against
curl's 506. Off Windows, Negotiate runs on the BCL's `NegotiateAuthentication` over the system
GSS-API (ADR-0142), and `SystemSecurityContextFactory` never set
`RequireMutualAuthentication`, so `GSS_C_MUTUAL_FLAG` was never asked. The hand-built route
(ADR-0171) asked it for every caller, SASL included.

curl 8.23.0 decides per caller: `Curl_gss_init_sec_context` adds `GSS_C_MUTUAL_FLAG` when its
caller passes `mutual_auth`. `spnego_gssapi.c` (HTTP and proxy Negotiate) and `socks_gssapi.c`
pass `TRUE`; `curl_sasl.c` keeps `mutual_auth` `FALSE` for SASL `GSSAPI`. With SSPI,
`spnego_sspi.c` asks `ISC_REQ_MUTUAL_AUTH` only with `CURLGSSAPI_DELEGATION_FLAG`, and
`socks_sspi.c` always asks it. For HTTP, curl reads `WWW-Authenticate` only on a 401, so the
AP-REP in the 200 is never checked (ADR-0248); asking mutual authentication adds no new failure.

## Decision

`SecurityContextRequest.MutualAuthentication` carries the caller's choice.
`NegotiateHttpAuthenticator` and `Socks5GssapiNegotiation` set it; SASL leaves it `false`.
`SystemSecurityContextFactory` maps it to `RequireMutualAuthentication`, and the hand-built
Kerberos context asks `MutualAuthentication | ReplayDetection` with it and `ReplayDetection`
alone without it, as `Curl_gss_init_sec_context` does. On Windows the router clears it for
Negotiate, because the SSPI route asks no delegation (ADR-0188), so curl's SSPI Negotiate never
asks mutual authentication there; SSPI Kerberos for SOCKS5 keeps it.

## Consequences

- Linux `--negotiate` sends `mutual-required` and gets the AP-REP: measured against the
  review's `curlreview/krb5-kdc:1` and `curlreview/apache-gssapi:1`, Curl and curl both print
  `200 hs=506` (`/both/` 506, `--anyauth` 723).
- SASL `GSSAPI` on the hand-built route no longer asks an AP-REP; the server's next message is
  the wrapped security-layer offer, which `SecurityContextSaslExchange` already answers
  (ADR-0184).
- Windows SOCKS5 GSS-API over SSPI now asks `ISC_REQ_MUTUAL_AUTH`, as `socks_sspi.c` does.

## Correction (BL-6273, 2026-12-03)

The Windows sentence in the Decision is superseded: curl's SSPI Negotiate does read `--delegation`
(ADR-0188's correction), and `spnego_sspi.c` asks `ISC_REQ_MUTUAL_AUTH` with `ISC_REQ_DELEGATE` for
`--delegation always`. The router asks mutual authentication for SSPI Negotiate exactly then, and
none for `none` and `policy`. Every other route is unchanged.
