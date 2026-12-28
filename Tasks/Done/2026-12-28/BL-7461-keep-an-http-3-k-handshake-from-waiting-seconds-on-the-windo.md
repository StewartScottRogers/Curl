---
id: BL-7461
title: Keep an HTTP/3 -k handshake from waiting seconds on the Windows chain build under CPU load
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltCertificateVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7461 — Keep an HTTP/3 -k handshake from waiting seconds on the Windows chain build under CPU load

## Goal

A `-k --http3-only` request on Windows is not held for seconds by certificate judging on a busy computer, or an ADR records why it is.

## Context

Found in BL-7457, whose Notes have the measurements: at 100% CPU, 8 requests at once, `X509Chain.Build` and the judging after it take 0.5 to 5.7 s, so `-m 5` ends some with `000` where curl 8.24.0 does not. No reply is lost. The verdict is still needed for `-v` and `%{ssl_verify_result}`.

## Acceptance criteria

- [x] The time from the server's certificate to the end of the handshake is measured before and after, or the ADR says why it cannot be shortened.
- [x] `-v` and `%{ssl_verify_result}` give the same verdict as before, pinned by a unit test.

## Notes

Decided not to change the judging: ADR-2003 has why. In short: the verdict is reported by every handshake before anything knows
who will ask, HTTPS over TCP builds the chain inside .NET's `SslStream` whatever Curl does, and a missed reader would print or
store a wrong verdict. Under `-k` the build fetches nothing (checked on loopback: a listener named by the leaf's AIA, OCSP and
CRL addresses got no connection; with downloads allowed it got one). No certificate check changed.
`Verify_ASelfSignedCertificateUnderInsecure_AcceptsItAndStillReportsVerifyResult18` pins the verdict `-v` and
`%{ssl_verify_result}` report under `-k`.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: edcfd0a2 983484a7.
- 2026-12-27: Doing -> Done. CI run 52211066811 passed
