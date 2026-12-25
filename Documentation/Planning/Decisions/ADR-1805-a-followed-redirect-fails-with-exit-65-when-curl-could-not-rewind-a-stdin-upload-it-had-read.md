# ADR-1805: A followed redirect fails with exit 65 when curl could not rewind a stdin upload it had read (BL-7157)

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation. Amends ADR-0033, ADR-1373 and ADR-1579.

## Context

STD-619: ADR-0033 passed an upload that cannot seek to the next hop as it stood, so a followed 301, 302, 307 or 308
sent an empty body and ended with exit 0. That is what curl does on Windows for `-T -` through a pipe, where the C
runtime's `lseek` of a pipe succeeds, but not elsewhere.

Measured on 2026-12-23 with curl 8.24.0 (the official Windows build, and `curlimages/curl:8.24.0` on Linux) against a
loopback server answering `307` after it read the body:

| Standard input | `-T -` on Windows | `-T .` on Windows | `-T -` and `-T .` on Linux |
| --- | --- | --- | --- |
| a pipe | sent again empty, exit 0 | exit 65, no second request | exit 65, no second request |
| a redirected file | sent again whole, exit 0 | exit 65, no second request | sent again whole, exit 0 |

The exit 65 message is `seek callback returned error 2`. On Windows `-T .` ends the same way for empty input, after a
`401` under `--anyauth`, and with `--limit-rate`, `--crlf` or `-X POST`. A 303, which drops the body, and an answer sent
before the body was read need no rewind and end with exit 0.

## Decision

- `RedirectFollower` asks a kept upload that is no `IUploadRewinder` whether curl could rewind it
  (`IRewindableUpload.CanRewind`), and ends the transfer with exit 65 before the next request when it says no.
  `IRewindableUpload` moves from the HTTP library to `Curl.Protocol.Abstractions` so that `Curl.Core` can ask.
- On Windows, `-T .` never rewinds once read, whatever standard input is: curl reads it there through a socket, which has
  no position to go back to.
- Under `--limit-rate` a redirected file is rewound too (`RewindableRateLimitedUploadStream`); it was sent again empty.

## Consequences

`FitnessStd619Tests` in `Curl.Core.UnitTests` and `Curl.Console.UnitTests` pin each case, with the platform injected.
