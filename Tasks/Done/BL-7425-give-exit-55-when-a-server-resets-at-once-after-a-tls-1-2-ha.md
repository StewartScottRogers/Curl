---
id: BL-7425
title: Give exit 55 when a server resets at once after a TLS 1.2 handshake on Windows, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7425 — Give exit 55 when a server resets at once after a TLS 1.2 handshake on Windows, as curl does

## Goal

On Windows, a server that resets the connection at once after a TLS 1.2 handshake ends Curl with exit 55 and `Send failure: Connection was reset`, as curl 8.24.0 (Schannel) does.

## Context

Measured by session lane 4 on 2026-12-26 beside BL-7416: TLS 1.2, reset 0 ms after the server's flight, curl 8.24.0 exits 55 and Curl 35, 20 runs of 20, the same before and after BL-7416 (ADR-1979). An earlier count in BL-7389, with `--cacert`, had Curl at 35 in 13 of 20 runs and 55 in 7, so timing plays a part. Exit 35 says that the handshake failed; for curl it had succeeded.

## Acceptance criteria

- [x] The case above, with `-k` and with a CA file, gives curl's exit code and message as often as curl itself does on the same computer; the counts are in the Notes.
- [x] A reset during the handshake still gives exit 35, and TLS 1.3 and the later resets of BL-7416 are unchanged.
- [x] A focused, platform-neutral unit test pins it and fails without the fix.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit `fix(tls): BL-7425 ...`; ADR-1992.
- Cause: a reset discards received bytes that no waiting read has taken, and Curl posted its read after sending its final flight, so the server's `Finished` was lost. .NET does not report the reset after receiving it: with a read 20 ms late a plain `SslStream` probe failed 30 of 30, and with the read posted before the flight 30 of 30 succeeded. So the fix is to have the read waiting; nothing is delayed or judged from timing.
- Two paths, both outside `touches`: `ConnectionStream` (held writes, the `SslStream` handshake) and `HandBuiltTlsProvider` (the hand-built client, which `--cacert` takes, flushes its flight). `SslStreamTlsProvider.cs` needed no change.
- Counts on Windows, TLS 1.2, server reset 0 ms, 20 runs, curl 8.24.0 then Curl before then Curl after: `-k` 55 x19-20 (35 x1 in one set), 35 x20, 55 x20; `--cacert` 55 x19 and 35 x1, 35 x20, 55 x20; `-x` HTTPS proxy 55 x20, 35 x20, 55 x20; `-p` tunnel 55 x19-20, 35 x20, 55 x20.
- Unchanged: reset during the handshake (on accept and after 500 ms) exit 35 as curl; TLS 1.3 at 0, 1000 and 8000 ms and TLS 1.2 at 8000 ms match curl. At 1000 ms the send races the reset in places: TLS 1.2 `-k` and proxy gave 55 once or a few times in 3 runs, before and after the change, and TLS 1.3 `--cacert` gave 56 x10 from curl and Curl alike.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 259a79b2 9c6f4988 748ececa c271975f.
- 2026-12-27: Doing -> Done. CI run 52092018678 passed
