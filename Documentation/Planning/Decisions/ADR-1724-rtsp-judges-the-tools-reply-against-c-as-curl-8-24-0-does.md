# ADR-1724: RTSP judges the tool's reply against `-C`, sends no `Range`, and follows curl 8.24.0's other reply rules

Status: Accepted. Decided by Claude under Stewart's delegation (2026-12-22).

Date: 2026-12-22

## Context

The outside fitness review (STD-545, BL-7018) found RTSP replies handled differently from curl 8.24.0. Measured with
`Record-CurlExchange.ps1` against the official 8.24.0 Windows build: the tool's `OPTIONS *` sends no `Range` for `-r`
or `-C` (curl 8.21.0 sent one, BL-1293), yet with `-C` it still expects a resumed reply; `--fail-with-body` writes the
body before exit 22; a `204` or `304` has no body whatever its `Content-Length`; after a 1xx reply, bytes that cannot
begin `RTSP/` fail with 8 at once; and a failed request reports `%{size_request}`.

## Decision

Match 8.24.0. The `-C` judgement is made only for the curl tool's transfer: a libcurl `PLAY`, `PAUSE` or `RECORD`
still sends its `Range` and takes the reply as it stands, because what real libcurl does there was not measured.

The finding's last row, a reused connection the server resets, is unchanged: measured on Windows, curl 8.24.0 also
gives 55 `Send failure` when the reset arrives before the second request is sent, and 56 `Recv failure` when it
arrives after, and Curl gives 56 in that second case too.

## Consequences

`RtspResumeCheck` holds the `-C` rules. `RtspRequestPlan.SendsRange` is true only for `PLAY`, `PAUSE` and `RECORD`.
