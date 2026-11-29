---
id: BL-6155
title: Open a new connection for an authentication retry through a forwarding proxy under --http2-prior-knowledge, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionExchange.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NtlmNegotiation.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Retry.cs, Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerPriorKnowledgeProxyTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6155 — Open a new connection for an authentication retry through a forwarding proxy under --http2-prior-knowledge, as curl does

## Goal

A request repeated within one transfer, such as a proxy authentication retry, opens a new connection when `--http2-prior-knowledge` was ignored for a forwarding proxy, as curl 8.18.0 does.

## Context

Found while doing BL-6152. Measured with curl 8.18.0s nghttp2 build (`Record-CurlExchange.ps1 -Script`): `-v -x http://127.0.0.1:P --proxy-digest -U u:p --http2-prior-knowledge http://a/` answered 407 writes `Connection #0 to host ... left intact`, `Issue another request to this URL: http://a/`, `Hostname 127.0.0.1 was found in DNS cache`, then connects again and writes `Ignoring HTTP/2 prior knowledge due to proxy` and `using HTTP/1.x` before the authenticated request: curl wants HTTP/2 alone, so it does not reuse an HTTP/1.x connection. Curl sends the retry on the same connection (`RetryOnSameConnection`, `HttpProtocolHandler.ConnectionExchange.cs`). Reuse by a later transfer is already refused by the pool (BL-6147, ADR-1491). Measure the other same-connection retries (redirect with `-L`, NTLM) before pinning them.

## Acceptance criteria

- [x] A unit test shows the authenticated retry of that command going out on a second connection, with the measured `-v` lines in order.
- [x] Without prior knowledge, and to an origin reached directly, the retry still goes on the same connection.
- [x] `dotnet build` is clean, the fast tests pass, and `Curl.Original.Protocol.Http.UnitLibrary` keeps 100% line and branch coverage.

## Notes

- Measured 2026-11-29, curl 8.18.0 nghttp2 build, `Record-CurlExchange.ps1 -HoldOpenMilliseconds -AnswerHeldRequests`
  (`-Script` serves one connection, so it cannot show the second), all `-sv -x http://127.0.0.1:P --http2-prior-knowledge`:
  proxy Digest 407, server Digest 401 and `-L` 302 reconnect; `--proxy-ntlm` answered Type 2 reconnects and sends
  Type 1 again, never Type 3, looping until `-m`, or `--max-redirs 2` gives `Maximum (2) redirects followed`, exit 47;
  an `Expect` 417 resend reconnects; a 417 after the body was sent is not resent.
- The built `curl.exe` then matched real curl's `*` and request lines for proxy Digest, `-L`, `--proxy-ntlm` (200 on the
  second connection) and the `--max-redirs 2` ending. For the early 417 it reconnects too, but writes the existing
  "while waiting for a 100" / left intact lines where this run of 8.18.0 wrote "while sending data" / shutting down;
  that wording turns on when the 417 arrives and was pinned against 8.21.0 (BL-260, BL-319), so it is left as it is.
- Decision and why: ADR-1507. Negotiate of more than one leg on this route was not measured (needs a SPNEGO server).
- The direct-origin half of criterion 2 is the existing
  `ExecuteAsync_Http2Digest401WhoseDataEndsTheStream_RetriesWithNoReset` (prior knowledge, stream 3, one connect) and
  the existing HTTP/1.1 retry tests; the forwarding-proxy half without prior knowledge is a new test.
- `touches` widened to `HttpProtocolHandler.NtlmNegotiation.cs` and `HttpProtocolHandler.Retry.cs` for the NTLM restart;
  no task in Doing on `origin/work/dark-factory` named either.
- Quality: one full `-Library` run flagged only the new NTLM method (complexity 12) and its helper (one branch); both
  were split and a re-score over the HTTP unit tests' coverage flags neither (its 4 failures are untouched members that
  other test projects cover, and the full run had passed them). Linux and macOS: the change and tests are
  platform-neutral (fake connections and authenticators).

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9a8ccbc8 3c078102 4a08a4be.
- 2026-11-29: Doing -> Done. A repeated request through a forwarding proxy under --http2-prior-knowledge opens a new connection, and NTLM sends Type 1 again there, as curl 8.18.0 does (ADR-1507).
