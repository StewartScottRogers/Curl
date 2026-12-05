---
id: AF-1006
title: No unit test handshakes with the FTPS stand-in without a client certificate
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:options-false:surviving-mutant
reproduction: mutation Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:28:false
task: BL-6356
tasks: BL-6356
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1006 - No unit test handshakes with the FTPS stand-in without a client certificate

## Summary

Medium finding from the quality auditor at `Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:28`: No unit test handshakes with the FTPS stand-in without a client certificate.

## Evidence

Location: `Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:28`

'private readonly TlsServerOptions options = new(certificate, [], false);' (RequestClientCertificate) mutated to 'true' survived. TlsServerOptions' verifier 'fails the handshake without one', so every ftps upstream case would fail. The only test that runs them, UpstreamCase_RunThroughCurl_HoldsTheRatchet, already fails on the baseline and was left out, and no unit test covers it.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:28:false -Member options -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

## Log

- 2026-12-04: filed proposed.
