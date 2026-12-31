---
id: AF-1121
title: The RFC 9579 PKCS#12 test never checks which RSA key was loaded
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs:AValidFileOfRfc9579_IsLoadedWithItsRsaKey:weak-assertion
reproduction: none
task: BL-7663
tasks: BL-7663
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1121 - The RFC 9579 PKCS#12 test never checks which RSA key was loaded

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs:59`: The RFC 9579 PKCS#12 test never checks which RSA key was loaded.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs:59`

The name promises the file's own RSA key. The only check of the key is `Assert.IsNotNull(key);`. Neither its modulus nor a match with the certificate's public key is asserted, so a wrong key would pass.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs -Pattern 'AValidFileOfRfc9579_IsLoadedWithItsRsaKey' -Context 0,12
```

- Expected: The key's parameters are compared with the expected ones.
- Actual: Assert.IsNotNull(key) is the only check of the key.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
