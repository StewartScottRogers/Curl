# ADR-1639: Reuse the BCL for universal primitives, hand-build curl's behaviour, and keep the platform behind an interface

Status: Accepted. Decided by Claude under Stewart's delegation, at his request (2026-12-15).

Date: 2026-12-15

## Context

"Base class library only" forbids packages, but says nothing about when to call a `System.*` API and when to write the code by hand. "Complete reimplementation is the default answer" pushes toward hand-building. An agent reading both can hand-build what the BCL already does well, and every hand-built helper must then meet the four quality gates and the audits.

Stewart also wants Curl's code to be a base for ports to other languages and platforms (2026-12-15). Port cost depends on where the code meets the platform, not on how much of it is hand-written: a call to `SHA256.HashData` ports as a rename, because every language has SHA-256, while a hand-built SHA-256 ports as some three hundred lines and their tests.

## Decision

Every piece of production code falls in one of three tiers:

| Tier | Examples | Rule |
|---|---|---|
| 1. Universal primitives | hex, base64, SHA-2, HMAC, UTF-8, collections, sorting | Call the BCL. Every target language has them, so a port is a rename. |
| 2. Curl's own behaviour | URL and header parsing, wire framing, `--write-out`, the date formats curl prints | Hand-build it in plain code, because the BCL's version differs from curl's bytes and the logic is what a port carries over. |
| 3. Platform-bound | sockets, the OS's TLS, SSPI and GSS-API, the file system | Keep it behind an interface (as `IConnection` does for protocol handlers), so a port replaces one adapter. |

Hand-building something tier 1 needs a stated reason: the BCL's answer differs from curl's bytes, the BCL lacks it on a platform Curl supports, or it is not AOT-safe. The reason goes in the commit message, or in an ADR when the piece is large.

Tier 2 code keeps to constructs that translate line for line: loops, arrays and plain types. `unsafe`, `stackalloc`, deep LINQ chains and source generators stay out of curl's behaviour logic unless measured behaviour needs them.

The rule applies in three places:

- `task-planner` gives every task that adds production code a "BCL survey" line in `Notes`: the `System.*` APIs it uses, or why none fits.
- Lanes follow the rule through `DarkFactory/LaneRules.md`, and interactive sessions through `CLAUDE.md`.
- `code-reviewer` reports a new tier-1 helper that duplicates a BCL API without a stated reason.

The rule is not an acceptance criterion on every task. A criterion must be checkable from the repository, and "the agent surveyed the BCL" is not. Where a task's tier is clear, it may state a checkable criterion such as "uses `Convert.ToHexString`; no hand-built hex encoder is added".

## Consequences

- Less hand-built code must meet the 100% coverage gates and pass the security audit.
- The behaviour a port carries over sits in plain tier-2 code. Curl's recordings and upstream's `tests/data` cases pin that behaviour in a form any language can run.
- Hand-built pieces that already exist are not rewritten under this ADR. A tier-1 duplicate found later is filed as an ordinary task.
