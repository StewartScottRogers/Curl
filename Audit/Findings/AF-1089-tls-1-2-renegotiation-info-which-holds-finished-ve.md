---
id: AF-1089
title: TLS 1.2 renegotiation_info, which holds Finished verify_data, is compared with SequenceEqual
auditor: security
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: security:Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs:CheckRenegotiationInfo:timing-leak
reproduction: none
task: BL-7565
tasks: BL-7565
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1089 - TLS 1.2 renegotiation_info, which holds Finished verify_data, is compared with SequenceEqual

## Summary

High finding from the security auditor at `Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs:299`: TLS 1.2 renegotiation_info, which holds Finished verify_data, is compared with SequenceEqual.

## Evidence

Location: `Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs:299`

Line 298 builds expected = [.. renegotiated.ClientVerifyData, .. renegotiated.ServerVerifyData], the previous handshake's Finished verify_data. Line 299 compares the server's bytes with it: decoded.Value.AsSpan().SequenceEqual(expected). SequenceEqual stops early on a difference. The path is reached on renegotiation (CreateRenegotiation -> Tls12ClientSettings.ForRenegotiationOf sets Renegotiated). The server's extension bytes reach the comparison directly. The Finished checks in the same class use CryptographicOperations.FixedTimeEquals. Practical exploitability is low, because the bytes arrive inside the protected connection and a mismatch aborts it.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs -Pattern 'SequenceEqual\(expected\)'
```

- Expected: No match: the verify_data is compared with CryptographicOperations.FixedTimeEquals.
- Actual: Tls12ClientHandshake.cs:299:        return decoded.Value.AsSpan().SequenceEqual(expected) ? null : TlsAlertDescription.HandshakeFailure;

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Ran Select-String -Path Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs -Pattern 'SequenceEqual\(expected\)': no match. Line 299 is now `return CryptographicOperations.FixedTimeEquals(decoded.Value, expected) ? null : TlsAlertDescription.HandshakeFailure;`.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
