---
id: BL-7283
title: Write the closing Failed to connect line once after the last address over HTTP/3
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7283 — Write the closing Failed to connect line once after the last address over HTTP/3

## Goal

Under `-v` over HTTP/3 the `Failed to connect to` line is written once, after the last address failed, as in curl 8.24.0.

## Context

Seen by session lane 3 on 2026-12-23 while comparing BL-7146 on Windows with `--http3-only -v https://localhost:<port>/`, where `::1` fails before `127.0.0.1`. curl 8.24.0 writes `QUIC connect to ::1 port N failed: ...` for the first address and the `Failed to connect to localhost:N after N ms: ...` line only at the end; Curl writes that line after each address. Exit codes agree.

## Acceptance criteria

- [x] With two addresses that fail, `-v` has one `Failed to connect to` line, after the last, and with one that fails and one that connects it has none, pinned by unit tests.
- [x] The error message and exit code are unchanged.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit 564f914759. Cause: `QuicDialer` wrote the closing line for every address. It now writes it once, after the last (ADR-0180 amended).
- Measured with curl 8.24.0 on Windows and Linux: an unusable `--cert`, `--curves` or `--tls13-ciphers` also tries every address, where Curl stopped at the first; the test that pinned the stop (AF-0827) now pins what curl does. The error and exit code are the same.
- The built curl gives curl's lines with both `localhost` addresses refused (exit 56 on Windows, 7 on Linux) and, on Windows, with a refused cipher (exit 59).
- Windows after the last rebase: Networking 6809, Http 3450, Console 3983, Conformance 4712 passed.
- Linux: WSL has no .NET SDK, so the tests ran in the local image `mcr.microsoft.com/dotnet/sdk:10.0`: Http 3468 and Quic 549 passed; Networking 6764 passed and 2 failed (`FindViolation_OpenSslBuildSmtpUtf8Mailbox...`, `MapOpenSsl30Code` in the container's OpenSSL, not this change).
- Gates: every member this task changed is at 100% lines and branches, complexity at most 10, measured from the Networking and Http unit tests alone. That run lists 7 Networking and 4 Http members this task did not change; other projects' tests cover those, and CI's whole-solution quality job passed at 4e59814ea4, before this commit.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 4060dfd6 8f2145da c271975f.
- 2026-12-24: Doing -> Done. CI run 51556096224 passed
