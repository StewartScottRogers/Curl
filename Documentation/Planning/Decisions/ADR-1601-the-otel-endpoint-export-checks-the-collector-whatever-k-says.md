# ADR-1601 — The --otel-endpoint export checks the collector's certificate whatever -k says

- **Status:** Accepted
- **Date:** 2026-12-10
- **Task:** BL-6663

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6663.

## Context

The outside fitness review of 2026-12-10 (finding EXT-191) ran `curl -k --otel-endpoint https://127.0.0.1:27013/v1/traces
http://127.0.0.1:27012/k1` against a collector with an untrusted self-signed certificate: the span was posted to it. Without `-k`
it was not. ADR-1134 has the export use curl's own connector, which carries the transfer's TLS options, so the collector's trust
followed the transfer's `-k` even when the transfer itself, plain HTTP here, made no TLS connection. Spans carry `url.full`, so a
collector reached without a certificate check can leak the transfer's URL to an active attacker.

curl keeps `-k` to the transfer's own server (`--proxy-insecure`, `--doh-insecure` for its other connections), and the OAuth2
extension already asks the connector to ignore `-k` for its endpoints through `ConnectTarget.IgnoresInsecure` (ADR-1593, the
OAuth2 one, BL-6660).

## Decision

- `OtlpHttpExporter` sets `ConnectTarget.IgnoresInsecure` on every export target. `--cacert`, `--capath`, a CA blob and
  `--pinnedpubkey` still apply, so a collector with a private CA is reached with `--cacert`.
- A collector whose certificate is refused gets no POST: the export fails with the connector's error as the existing `otel`
  warning in `--log-file`, and the transfer's result and exit code do not change (ADR-1134).
- No `--otel-insecure` is added; one would be its own `--otel-*` option, never `-k`.

## Consequences

`-k` no longer reaches the OTLP collector. An export to a collector with a self-signed certificate needs `--cacert`, which then
also applies to the transfer's own server, as curl's `--cacert` always does.
