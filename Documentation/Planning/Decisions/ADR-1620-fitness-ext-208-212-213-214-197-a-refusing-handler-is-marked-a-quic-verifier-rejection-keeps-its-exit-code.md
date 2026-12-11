# ADR-1620: A handler that refuses every authorization is marked so the OAuth2 flow refuses first; a QUIC verifier rejection keeps its exit code (BL-6715)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

Fitness findings EXT-208, EXT-212, EXT-213, EXT-214 and the Windows part of EXT-197.

- EXT-208: the OAuth2 transfer hook runs before the protocol handler, so with a plugin (`curl-proto-<scheme>`) URL it fetched a token (sending the client secret) and the helper handler then refused the resulting `Authorization` header with a message naming `-H`, which the user did not give.
- EXT-212: the WebTransport, DNS-over-QUIC and DnsQuery certificate verifiers passed only the TLS provider's message to the QUIC handshake, which always reported exit 60, so a `--pinnedpubkey` mismatch (exit 90 everywhere else) became 60.
- EXT-213: coap reported no response code to the transfer, so `%{response_code}` was 000.
- EXT-214: `--http-file` sent a body with curl's default `Content-Type: application/x-www-form-urlencoded` though the file gives none.
- EXT-197: on Windows a closed UDP port is the connector's `DatagramPortUnreachableException` (a `SocketException` with `ConnectionReset`), which the WebTransport handler caught as a reset CONNECT-UDP tunnel (exit 56) before the engine could report the connect failure (exit 7).

## Decision

- `IAuthorizationRefusingProtocolHandler` (in `Curl.Protocol.Abstractions`) marks a handler that can never be handed an authorization; `HelperProtocolHandler` is one. `TransferHookingProtocolHandler` lends hooks `TransferHookServices.HandlerRefusesAuthorization`, and the OAuth2 hook then fails with exit 4 naming the flow option (`--oauth2-client-credentials`), before any endpoint is asked. A transfer whose `-H` gives `Authorization` is still left to the handler's own refusal.
- A certificate verifier gives the QUIC handshake its rejection as the `(CurlExitCode, string)` pair the hand-built TLS provider already uses, and `QuicHandshakeFailures.FromTls` keeps that exit code and message; a rejection that is any other object stays exit 60.
- coap attaches `TransferReport.ResponseCode` (class times 100 plus detail) to every response's result, including `-f` failures.
- A `.http` request with a body and no `Content-Type` header gets `-H "Content-Type:"`, which removes curl's default.
- The WebTransport handler leaves a port-unreachable refusal to the engine (exit 7).

EXT-198 (the same `size_upload` for `-d` and `-T` after a refused publish in mqtt5, stomp, redis and kafka) is not part of this decision.
