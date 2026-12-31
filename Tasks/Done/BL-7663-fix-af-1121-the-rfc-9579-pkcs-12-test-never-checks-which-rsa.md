---
id: BL-7663
title: Fix AF-1121: The RFC 9579 PKCS#12 test never checks which RSA key was loaded
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7663 — Fix AF-1121: The RFC 9579 PKCS#12 test never checks which RSA key was loaded

## Goal

The defect the audit office reported as AF-1121 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1121 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs:59`

Location: `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs:59`

The name promises the file's own RSA key. The only check of the key is `Assert.IsNotNull(key);`. Neither its modulus nor a match with the certificate's public key is asserted, so a wrong key would pass.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/Pkcs12Pbmac1Tests.cs -Pattern 'AValidFileOfRfc9579_IsLoadedWithItsRsaKey' -Context 0,12
```

- Expected: The key's parameters are compared with the expected ones.
- Actual: Assert.IsNotNull(key) is the only check of the key.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 38e7364554. The test now compares the private key's modulus with the certificate's and verifies a signature of the key with the certificate. Networking unit tests 8567 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
