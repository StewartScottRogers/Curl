# ADR-1718: The body of a CONNECT's 407 is skipped only when the reply is curl's authentication problem

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7003
- Decided by Claude under Stewart's delegation.
- Amends: ADR-1465

## Context

STD-475: a proxy that refuses a CONNECT's credentials with a `407` whose chunked body never ends kept Curl reading
until `-m` (exit 28); curl exits 7 at once. BL-6883 had skipped a `Content-Length` body whenever a credential was
sent, and no chunked body. Measured (BL-7003 Notes):

| 407 to a CONNECT that sent a credential | Body | curl |
|---|---|---|
| offers the Basic or Digest scheme sent (8.24.0, Linux and Windows) | endless, chunked or `Content-Length`; malformed chunks | exit 7 at once, no `Ignore ...` line under `-v` |
| offers another scheme, or none (8.24.0) | the same | reads it: exit 28, or 56 when malformed |
| `--proxy-ntlm`, a bare `NTLM` to the second Type 1 (8.22.0, Schannel) | endless chunked | exit 7 at once; under `-f`, exit 22 `HTTP response code said error` |

No curl 8.24.0 build at hand supports NTLM. A bare `NTLM` refusing a Type 3 was **not measured**: curl 8.22.0's
source sets the same `authproblem` for it.

## Decision

- `ConnectTunnelVerboseLines.DrawsAuthenticationProblem` decides whether an unanswered `407`'s body is skipped, whatever its framing.
  Every other unanswered `407`'s body is read.
- That rule also covers an NTLM value refused by a bare `NTLM`, so `-f` prints the generic exit 22 text for it too.
  A refused Type 3 follows the same rule, on the source's word.

## Consequences

- With `-U` and a `407` that offers only another scheme, or none, an endless body now ends with the timeout's exit
  28 and a cut or malformed one with exit 56, as in curl; BL-6883 exited 7.
- Under `--proxy-anyauth` curl answers the bare `NTLM` to its first Type 1 with a second one, so it reads that body; Curl
  gives up there and so skips it. BL-7108 closes that difference.
