---
id: AF-1136
title: TlsClientOptions.AllowEarlyData says no provider applies it, but the hand-built provider does
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:AllowEarlyData:false-doc-comment
reproduction: none
task: BL-7678
tasks: BL-7678
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1136 - TlsClientOptions.AllowEarlyData says no provider applies it, but the hand-built provider does

## Summary

High finding from the truthfulness auditor at `Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:119`: TlsClientOptions.AllowEarlyData says no provider applies it, but the hand-built provider does. Reported by an auditor flagged unreliable in 2026-12-30_1323.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs:119`

The doc comment ends 'neither provider applies it yet'. HandBuiltTlsProvider.cs:871 applies it: `_options.AllowEarlyData && OffersTls13 && EarlyDataProtocolOf(session) is { } protocol && ...`. TlsClientRouting.cs:32 also routes a connection on `options.AllowEarlyData` with the reason '--tls-earlydata sends 0-RTT early data'. An agent reading the comment would conclude the option has no effect or still has to be built.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs,Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs -Pattern 'neither provider applies it yet|_options.AllowEarlyData'
```

- Expected: The comment says the hand-built provider applies the option.
- Actual: The comment says 'neither provider applies it yet' and HandBuiltTlsProvider.cs:871 applies it.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
