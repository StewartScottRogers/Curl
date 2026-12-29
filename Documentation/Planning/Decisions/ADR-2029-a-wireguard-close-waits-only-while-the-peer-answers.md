# ADR-2029: A --wireguard close waits only while the peer answers

- Status: Accepted
- Date: 2026-12-28
- Decided by Claude under Stewart's delegation
- Task: BL-7550

## Context

The user-space TCP connection's `DisposeAsync` sent FIN and waited until everything sent was acknowledged or the
connection failed. A curl program does not wait for the other side's answer to its close: the kernel retransmits after
the program has ended. Measured against a real peer (wireproxy) behind a relay that went silent after the body: Curl
had all 1000 bytes and exited 210.7 s later, and with `-m 30` it exited 28 although the transfer was complete.

## Decision

- With only the FIN unacknowledged, the close waits `CloseAcknowledgementLimit`, 1 s, then ends.
- With data unacknowledged, this stack is the only thing that can retransmit it, so it waits
  `UnacknowledgedDataLimit`, 10 s, each time the peer acknowledges more, and ends when 10 s bring nothing.

## Consequences

- A peer that goes silent costs at most 1 s after a finished download. `-m` expiring inside that second still ends the
  transfer with exit 28.
- An upload whose last bytes the peer stops acknowledging ends after 10 s without an error, as curl's ends when the
  kernel holds the unsent bytes.
