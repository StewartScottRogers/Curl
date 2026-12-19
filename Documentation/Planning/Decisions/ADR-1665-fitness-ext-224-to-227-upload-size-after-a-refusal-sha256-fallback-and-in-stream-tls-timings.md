# ADR-1665: A refused call still reports its upload size, Kafka falls back to SCRAM-SHA-256, in-stream TLS and a pin mismatch report their times

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6905; fitness findings EXT-224, EXT-225, EXT-226, EXT-227). Builds on ADR-1317 and ADR-1610.

## Context

Extensions are tested against their specification and the finding, not against curl.

- EXT-224: grpc, signalr and mcp reported `%{size_upload}` 0 when the server received the call and then refused it, where ADR-1610 made the broker protocols report the bytes they sent.
- EXT-225: Kafka stores SCRAM credentials per mechanism (KIP-84). A broker that enables both SCRAM mechanisms made the client pick SCRAM-SHA-512 (ADR-1317), so a user with only SCRAM-SHA-256 credentials was refused.
- EXT-226: a `--pinnedpubkey` mismatch (exit 90) on a direct-TLS extended protocol left every `%{time_*}` 0, because the engine kept a failed connect's timings only for exit 35 and 60.
- EXT-227: natss and xmpp STARTTLS upgrade the connection inside the handler, so the connector never stamped the TLS handshake and `%{time_appconnect}` was 0.

## Decision

- grpc, signalr and mcp put the `-d` body's length in `TransferReport.UploadSize` on a failure that happens after the call was sent (a non-zero `grpc-status`, a hub completion or close error, a tool `isError`, a wire or transport error); a failure before the call was sent (a refused handshake, an initialize error) reports 0.
- Kafka keeps the strongest-first choice. When the broker refuses the SCRAM-SHA-512 credentials with the login error and its handshake listed SCRAM-SHA-256 as enabled, the client reconnects and logs in with SCRAM-SHA-256; SCRAM-SHA-256 refused ends with exit 67 as before. The fallback, not `--login-options AUTH=`, is chosen because the option is still not carried to extensions (ADR-1317).
- The engine's recorder keeps a failed connect's timings for exit 90 as it does for 35 and 60, so `%{time_connect}` and `%{time_total}` are the times measured so far.
- `TransferReport.TlsUpgradeCompletedAt` is the clock stamp at which a handler's in-stream TLS handshake finished. Nats and Xmpp set it from the transfer's `TimeProvider`; the engine reports it as `%{time_appconnect}` (and the transfer is ready after it) when the connector stamped none.

## Consequences

A Kafka user with SCRAM-SHA-256 credentials costs one more refused connection on a broker that enables both. The engine counts a pin mismatch in `%{num_connects}`, as it does an untrusted certificate.
