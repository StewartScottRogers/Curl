---
id: BL-7177
title: Fix fitness finding EXT-272: `--quic-migrate` does not save a download when the network path is lost
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/QuicMigration/Curl.Extension.QuicMigration.UnitLibrary/MigratingDatagramChannel.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7177 — Fix fitness finding EXT-272: `--quic-migrate` does not save a download when the network path is lost

## Goal

Finding EXT-272 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-272 [Medium] (new): `--quic-migrate` does not save a download when the network path is lost

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Medium, Confirmed (Lin; 5 of 5 downloads that lost their path failed)
- **Area:** `--quic-migrate`
- **Set-up:** In a Linux network namespace, two veth pairs lead to a second namespace that holds 10.9.0.1. Routes to it go by `va` (10.1.0.2, metric 10) and `vb` (10.2.0.2, metric 20). An aioquic HTTP/3 server on 10.9.0.1:P sends 1,200,000 bytes over about 6 seconds.
- **Repro:** `curl -m 12 --cacert ca.pem --http3-only --quic-migrate --connect-to localhost:P:10.9.0.1:P https://localhost:P/ -o out`. After 2 seconds run `ip link set va down`.
- **Expected:** The download finishes over `vb`. Help: "Moves a QUIC transfer to a new local address when its network path is lost after the handshake", and the option text "Keep a QUIC transfer alive across a local address change".
- **Actual:** `curl: (28) Operation timed out after 12000 milliseconds with 120000 out of 1200000 bytes received`. The server log shows no packet from the new address until curl closes the connection at its time limit. Removing the address instead of the link gives the same result. An upload (`-T`, 3 MB) under the same loss completes with 201 in both runs, and stalls without the option, so migration itself works.
- **Likely source:** `Extended/Features/QuicMigration/…/MigratingDatagramChannel.cs` moves only when a send or receive returns a socket error. My inference: a client that is only receiving sends nothing, so no error occurs. A periodic PING or a local address-change event would trigger the move.
- **Acceptance:** The repro exits 0 with 1,200,000 correct bytes, and the server sees 10.2.0.2 during the transfer.

## Acceptance criteria

- [ ] EXT-272's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
