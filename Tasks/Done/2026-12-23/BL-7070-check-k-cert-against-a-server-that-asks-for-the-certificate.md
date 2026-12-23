---
id: BL-7070
title: Check -k --cert against a server that asks for the certificate by TLS 1.2 renegotiation
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientConnection.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltHandshakeMessageTrace.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7070 — Check -k --cert against a server that asks for the certificate by TLS 1.2 renegotiation

## Goal

On the OpenSSL build, `--cert`, with and without `-k`, works against a server that requests the client certificate by renegotiating, as curl 8.24.0 does.

## Context

Suspected by the review of BL-6974 (22a77fc4d4): `-k` with a client certificate now uses the hand-built client, which ignores a HelloRequest, so Apache with a per-directory `SSLVerifyClient` over TLS 1.2 may stall. Verified connections already had this limit. Measure curl 8.24.0 and Curl against such a server first; if both fail alike, record that and close.

## Acceptance criteria

- [x] Curl gives curl 8.24.0's result for a TLS 1.2 per-directory `SSLVerifyClient` request, with and without `-k`, and a unit test pins it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in the commit titled `fix(tls): BL-7070 renegotiate at a TLS 1.2 HelloRequest`. ADR-1760 records the decision and amends ADR-0154, point 3.

Cause: the hand-built TLS 1.2 client ignored a HelloRequest, so the server never got the certificate. The transfer did not stall: against
`openssl s_server` both ended with exit 0 and the body, but only curl had sent the certificate.

Measured on Linux with curl 8.24.0 (OpenSSL 4.1.1) against `openssl s_server -tls1_2` with its `R` command and `-no_resumption_on_reneg`,
the way Apache asks for a per-directory certificate. Apache itself was not run. Curl after the fix gives curl's exit code, output and `-v`
lines with `-k`, with `--cacert`, with `--no-sessionid`, with `--tls-max 1.2`, for two renegotiations in a row, for a resumed one, and for a
server that refuses the certificate (exit 56). The renegotiation's ClientHello differs only as the first one does: no ffdhe groups and three
point formats.

Tests: `Tls12ClientRenegotiationTests` and `HandBuiltHandshakeMessageTraceTests`, each seen failing without the fix. The solution-wide build
and test were not run; the changed projects, their Integration tests, Conformance and Console were.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: f781ff31 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
