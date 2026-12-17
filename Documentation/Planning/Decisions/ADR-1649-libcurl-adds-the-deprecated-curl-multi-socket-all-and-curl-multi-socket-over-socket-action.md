# ADR-1649 — Libcurl adds the deprecated curl_multi_socket_all and curl_multi_socket over the socket action

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6819
- Amends: ADR-0588
- Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0 still exports `curl_multi_socket_all` and `curl_multi_socket` (deprecated since 7.19.6).
`lib/multi.c` runs all three through `multi_socket`: `curl_multi_socket` is `curl_multi_socket_action` with
`ev_bitmask` 0, and `curl_multi_socket_all` performs every transfer and then reassesses the sockets,
keeping a perform error (`multi: return the error from curl_multi_socket_all`, 4c0e5e07c9). `Libcurl` had
neither (ADR-0588 covers only `curl_multi_socket_action` and `curl_multi_assign`).

## Decision

- `CurlMulti.SocketAllAsync` is `SocketActionAsync(CurlMultiSockets.Timeout, CurlSocketSelect.None)` and
  `CurlMulti.SocketAsync` is `SocketActionAsync(socket, CurlSocketSelect.None)`: the managed engine's
  transfers run on their own, so the socket action already moves every transfer on, tells the callbacks and
  answers `AbortedByCallback` from a callback that returned -1 without a later step overwriting it. Nothing is
  duplicated and the engine seam gains no member.
- Both are public and not marked `[Obsolete]`: libcurl 8.24.0 compiles them without a deprecation warning
  for its own tests, and an `Obsolete` attribute would fail every warnings-as-errors consumer.

## Consequences

A program ported from C that still calls `curl_multi_socket_all` or `curl_multi_socket` finds them in
`Libcurl`. Tests in `Libcurl.UnitTests` pin both against the real engine.
