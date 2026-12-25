---
id: BL-7177
title: Fix fitness finding EXT-272: `--quic-migrate` does not save a download when the network path is lost
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/QuicMigration, Wire/Quic, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IPathCheckingDatagramChannel.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed: 2026-12-23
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

- [x] EXT-272's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit "fix(quic-migrate): BL-7177 ..." (927407a1ae), ADR-1886. Cause: a client that is only receiving sends nothing once
the path is lost, so no socket error ever triggered the move. The QUIC connection now has the path checked and sends a
PING after a quiet second.

Checked 2026-12-23 on Linux with the built curl (self-contained non-AOT linux-x64 publish), two veth paths between two
network namespaces in a local container, and nginx (HTTP/3, `limit_rate 200k`, 1,200,000 bytes) rather than the
reviewer's aioquic server. The path was cut after about 330,000 bytes. With `--quic-migrate`: exit 0 and identical
bytes, three times with `va` down and once with its address removed; about 1.45 MB arrived on `vb`, so the server sent to
the second address (nginx's access log keeps the address the request began on, so it does not show it). Without the
option: exit 28 with 360,448 bytes. An upload under the same loss was not rerun. The solution-wide build and test box is
left for CI. The task was claimed after its commit was pushed.

Seen to fail (session lane 4, 2026-12-23): with the path check doing nothing, the QuicConnection test times out and the path check tests fail, after two of them were strengthened to assert the probe was opened and disposed; the before-handshake test, a guard, fails when its guard is removed.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 755376a1 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
