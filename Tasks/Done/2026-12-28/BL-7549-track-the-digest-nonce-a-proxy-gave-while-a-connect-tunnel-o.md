---
id: BL-7549
title: Track the Digest nonce a proxy gave while a CONNECT tunnel opens
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7549 — Track the Digest nonce a proxy gave while a CONNECT tunnel opens

## Goal

A CONNECT proxy that asks for Digest, then Basic, then Digest again is answered as curl 8.24.0 answers it, and a timed-out silent upload ends with curl's words.

## Context

Found by session lane 3 on 2026-12-28 during BL-7542 and BL-7448, measured with curl 8.24.0 on Windows and Linux.

- `-p --proxy-anyauth -U u:p`, and 407 replies that offer Digest, then Basic, then Digest. With `stale=true` in the last one curl answers it with Digest and the tunnel opens; Curl ends with exit 7. Without it both end with exit 7, but curl's `-v` first writes `Digest authentication problem, ignoring.` and Curl's does not. For a forward proxy this is done (ADR-2024); the tunnel code looks only at the answer sent last.
- Linux only (Windows not measured): `-m 3 -T -` or `-T .` from a pipe that gives two bytes and then nothing for 5 s. Both exit with 28; curl writes `Timeout was reached`, Curl `Operation timed out after N milliseconds with 0 bytes received`. This one is in the HTTP or engine library, not in the `touches`.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by session lane 3 on 2026-12-28 in 7741cdecb6; ADR-2024 and ADR-2021 are amended. Measured with curl 8.24.0 on Windows and Linux, against servers on this computer only.

**CONNECT tunnel.** 29 sequences of 407 replies (Digest, stale Digest, Basic, both in either order, none) under `--proxy-anyauth`, `--proxy-digest` and `--proxy-basic`: the CONNECTs the proxy received, the exit codes and the `-v` lines equal curl's in all 29, on both platforms.

- Cause: the tunnel tried each of Basic and Digest once and looked only at the answer sent last. It now follows the proxy as often as that changes, and remembers that it holds the proxy's Digest nonce (`TunnelRequest.HoldsDigestNonce`), also over a new connection.
- Also corrected: after a 407 that offers the refused scheme and the other one together, Curl tried the other one and could succeed; curl ends with exit 7, and so does Curl now.

**`-m` and a silent pipe.** Linux: `Timeout was reached`, and `-v` `operation aborted by callback`, for `-T -` and `-T .`, equal to curl. On Windows curl writes `Operation timed out after N milliseconds ...`, which Curl already did. Only HTTP was measured.

**Proxy credentials over hops** (asked for by the coordinator; left unmeasured in BL-7542). 189 redirect chains on each platform: forward proxy then `https` tunnel, the reverse, and all three hops, with the second hop at the same proxy, another proxy (`http_proxy` and `https_proxy`, one `-U` or a user in each URL) or none, under `--proxy-anyauth`, `--proxy-digest` and `--proxy-basic`. The log of both proxies and of the target, inside the tunnel and direct, shows for Curl and for curl:

- No request that reached a target, 116 of Curl's and 109 of curl's on each platform, held a `Proxy-Authorization`.
- No proxy received the other's nonce, or the other's user when each URL names its own.

177 of the 189 chains end as curl's do. In the other 12 Curl ends with 200 and curl with the 407: curl sends the last answer with the first request of the next hop, also a Basic one to another proxy, and gives up when it is refused; Curl starts the hop without one and answers the 407. Curl therefore also sends one request more in chains that end alike. This was measured on the build before the tunnel fix, which does not change what a hop starts with.

**Other differences, left:**

- `-T .` from a slowly filled pipe on Linux: in one run curl wrote no `operation aborted by callback` before `Timeout was reached`; with `-T -` it did.
- Windows, `-m 3 -T -`, a server that has closed, and a pipe silent for 5 s: curl stays in its read past `-m` and ends with exit 55 after 5 s; Curl ends with exit 28 after 3 s. curl also overruns `-m` until the pipe gives data when the server is alive.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52360801676 passed
