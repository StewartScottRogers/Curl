---
id: BL-7565
title: Close the TLS and PKCS#12 test gaps and compare renegotiation data in constant time
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests, Security/Tls]
requirement: none
created: 2026-12-28
completed:
---
# BL-7565 — Close the TLS and PKCS#12 test gaps and compare renegotiation data in constant time

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **AKeyBelowTheSecurityLevel_IsExit58 never checks the exit code** (High, `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs:175`)
  - Key: `quality:Transfer/Networking/Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs:AKeyBelowTheSecurityLevel_IsExit58:name-lies`
  - The body asserts whether a certificate loaded and failure?.ErrorMessage. The promised 58 (CurlExitCode.SslCertProblem) is never asserted, so a refusal with the same text and another exit code passes.
- **Surviving mutant in Repaired (Pkcs12RsaKeyParts.cs:53): primes.P - 1 -> primes.P + 1** (Medium, `Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:53`)
  - Key: `quality:Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:Repaired-minus1:surviving-mutant`
  - The mutant computes a wrong private exponent and wrong CRT parts for a repaired PKCS#12 RSA key, the values this class exists to compute. AWrongPartThatTheOthersGive_IsUsed still passed on Windows because it checks only that the loaded key signs correctly; the likely reason is that Windows recomputes those parts from the primes on import. No test compares the repaired parts themselves. The same test may kill the mutant on Linux, which was not run.
- **TLS 1.2 renegotiation_info, which holds Finished verify_data, is compared with SequenceEqual** (High, `Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs:299`)
  - Key: `security:Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs:CheckRenegotiationInfo:timing-leak`
  - Line 298 builds expected = [.. renegotiated.ClientVerifyData, .. renegotiated.ServerVerifyData], the previous handshake's Finished verify_data. Line 299 compares the server's bytes with it: decoded.Value.AsSpan().SequenceEqual(expected). SequenceEqual stops early on a difference. The path is reached on renegotiation (CreateRenegotiation -> Tls12ClientSettings.ForRenegotiationOf sets Renegotiated). The server's extension bytes reach the comparison directly. The Finished checks in the same class use CryptographicOperations.FixedTimeEquals. Practical exploitability is low, because the bytes arrive inside the protected connection and a mismatch aborts it.
- **AF-1048 still reproduces** (`Audit/Findings` on the `audit` branch): The reproduction still matches, in the helper AssertTls13IsAvailableAsync (SslStreamTlsProviderTests.cs:1328). The named test calls it at line 355, so it can still end as inconclusive.
- **AF-1049 still reproduces** (`Audit/Findings` on the `audit` branch): The reproduction still matches, in the helper AssertTls13IsAvailableAsync (SslStreamTlsProviderTests.cs:1328). The named test calls it at line 375, so it can still end as inconclusive.
- **AF-1050 still reproduces** (`Audit/Findings` on the `audit` branch): The reproduction still matches, in the helper AssertTls13IsAvailableAsync (SslStreamTlsProviderTests.cs:1328). The named test calls it at line 395, so it can still end as inconclusive.

## Acceptance criteria

- [ ] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c c271975f efc6e1b7.
