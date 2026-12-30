---
id: BL-7609
title: Count a proxy Digest login after a refused answer as each platform's curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7609 — Count a proxy Digest login after a refused answer as each platform's curl does

## Goal

After a proxy refuses a Digest answer with a 407 without `stale=true`, Curl uses the nonce and count that the platform's curl 8.24.0 uses.

## Context

Left over from BL-7596, which settled the server login: the Windows (SSPI) build keeps the nonce and counts on, the Linux (OpenSSL) build takes the new nonce and counts from 1 (ADR-2024). For a proxy login Curl keeps the nonce on every platform. That matches curl on Windows; the Linux build's proxy login was not measured.

## Acceptance criteria

- [x] curl 8.24.0's OpenSSL build on Linux is measured for refused proxy answers, with `--proxy-digest` and `--proxy-anyauth`, for `http` through `-x` and for a CONNECT, and Curl's nonce and count are the same.
- [x] The Windows sequences of BL-7596 still match.
- [x] Unit tests pin each platform's answer.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 2, 2026-12-29. Fixed in two commits (`fix(http)` and `fix(networking)`, both BL-7609); ADR-2024 amended.

Measured with curl 8.24.0 (Windows: the official build; Linux: `i81b4u/byo-curl:8.24.0`, OpenSSL), a loopback proxy answering 407s that name a new
nonce each time. Each entry is the nonce and count of every `Proxy-Authorization`; `G` is a GET and `C` a CONNECT. Digest and anyauth gave the same.

| Case | Windows | Linux |
| --- | --- | --- |
| `--retry 3`, always refused, `-x` | a1, a2 ... a7 | a1, b1, b2, d1, d2, f1, f2 |
| the same, CONNECT (`-p`) | a1, a2 ... a7 | a1, b1, b2, d1, d2, f1, f2 |
| `stale=true` on the second 407, `-x` | a1, b1, b2, b3 | a1, b1, c1, c2 |
| the same, CONNECT | a1, b1, b2, b3 | a1, b1, c1, c2 |
| three URLs, one handle each, `-x` and CONNECT | a1, c1 (e1) | a1, c1 (e1) |
| Basic offered, `--retry`, reconnect refused | basic | basic |
| reconnect refused after the answer, `-x` | a1 | a1 |

Curl matches every row on both platforms. The one difference measured: a CONNECT whose reconnect to send its answer is refused; curl's retry answers
that 407 at once, Curl's does not (filed as BL-7641).

Cause: Curl kept the nonce on every platform for a forwarded request, did not send a refused kept answer once more, and kept nothing of the proxy's
login across a refused CONNECT.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: c7ee7078 84fa382a 944dd7db c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
