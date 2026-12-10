---
id: BL-6677
title: Finish fitness finding STD-401: Linux -v TLS trace parts (b) false verified block on a client-cert handshake failure, (c) ALPN offer and Trust Anchors order around Client hello, (d) TLS 1.3 client CERT verify/Finished, TLS 1.2 stray change cipher spec, close notify and post-handshake alert lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd401PartsBcdTests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6677 — Finish fitness finding STD-401: Linux -v TLS trace parts (b) false verified block on a client-cert handshake failure, (c) ALPN offer and Trust Anchors order around Client hello, (d) TLS 1.3 client CERT verify/Finished, TLS 1.2 stray change cipher spec, close notify and post-handshake alert lines

## Goal

On Linux and macOS, -v prints curl's OpenSSL TLS trace for parts (b), (c) and the handshake lines of (d) of STD-401.

## Context

Parts (b) to (d) of fitness finding STD-401; see the BL-6633 text below.

Done: (b) a server-ended handshake prints only the offer and the failure; (c) the offer precedes the Client hello and the trust lines follow it; (d) TLS 1.3 client CERT verify and Finished (OUT), no TLS 1.2 (IN) change cipher spec. Not done: close notify and post-handshake alerts (BL-6681).

## Acceptance criteria

- [x] <!-- A statement someone else can check from the repository without asking a question. -->


## Notes

Cause: (c) the OpenSSL build's trust event was reported before the held handshake messages and the ALPN offer after them; (b) a handshake the server ended still printed what the verifier had been shown; (d) the TLS 1.3 client's Certificate, CertificateVerify and Finished leave as one flight and the observer was told only the first, and the server's TLS 1.2 change_cipher_spec was traced.
Fix: `HandBuiltHandshakeMessageTrace` reports the ALPN offer as the handshake is set up, holds the trust event until after the first message, and drops the server's change_cipher_spec below TLS 1.3; `TlsHandshakeEvent.AlpnOfferReported` keeps the handshake lines from offering twice; `HandBuiltTlsProvider.PeerEnded` prints nothing negotiated when the peer ended the handshake; `Tls13ClientConnection` tells the observer each message of a flight. Verified with a linux-x64 publish run in WSL against `openssl s_server` (TLS 1.2 and 1.3, with and without a client certificate) beside curl 8.18.0.
Tests: `TlsHandshakeMessageObserverTests`, `HandBuiltHandshakeMessageTraceTests`, `HandBuiltTlsProviderTests.Std401`, `FitnessStd401PartsBcdTests`.
Open: close notify and post-handshake alert lines (BL-6681).

## Log

- 2026-12-10: Created.

## Context (from BL-6633)

BL-6633 fixed STD-401 part (a): the refused-certificate trace now prints `OpenSSL verify result: <hex>` and the negotiated group and signature (no `[blank] / UNDEF`). Still open from the finding (see BL-6633's Context for the verbatim text, curl 8.23.0): (b) TLS 1.2 server requiring a client cert, none sent, must print only the alert line and `TLS connect error` (no `SSL connection using`, no `Server certificate:` block, no "verified via OpenSSL"; it did not reproduce in unit-level reading of SslStreamTlsProvider.JudgeFailedHandshake, so reproduce with `openssl s_server -Verify 1 -tls1_2` first); (c) `ALPN: curl offers` before `Client hello (1)`, `SSL Trust Anchors:` after it; (d) `(OUT) CERT verify (15)` and `(OUT) Finished (20)` for a TLS 1.3 client cert, no `(IN) TLS change cipher` on TLS 1.2, `(IN) TLS alert, close notify (256)` after the server closes, and TLS 1.3 post-handshake `certificate_required` lines `TLS alert, unknown (628)` and `OpenSSL SSL_read: ...`.
- 2026-12-10: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-10: Doing -> Done. STD-401 parts b, c and the handshake lines of d fixed; close notify and post-handshake alerts filed as BL-6681
